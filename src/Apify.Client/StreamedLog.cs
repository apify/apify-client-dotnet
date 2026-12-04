using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Apify.Client.Options;
using Apify.Client.Resources;

namespace Apify.Client;

/// <summary>
/// Redirects a run's or build's live log to a sink, one complete message at a time, as the reference client's
/// <c>StreamedLog</c> does: it reads the raw log stream, splits it at the ISO 8601 timestamps that start each message
/// and passes each message to the <c>toLog</c> callback.
/// </summary>
/// <remarks>
/// Each callback argument is one complete, trimmed message. Redirection runs on a background task started by
/// <see cref="Start"/> and drained by <see cref="StopAsync"/> or disposal. A log stream that breaks off while the run
/// goes on is reopened, and the redirection continues after <see cref="LastRedirectedAt"/>. An error the redirection cannot
/// recover from ends it with a warning on the standard error output and does not fail the caller.
/// </remarks>
public sealed class StreamedLog : IAsyncDisposable
{
    /// <summary>
    /// Matches the ISO 8601 UTC timestamp (<c>2024-01-02T03:04:05.678Z</c>) that starts each message of the Apify log;
    /// a message can span several lines.
    /// </summary>
    private static readonly Regex MessageMarker = new(
        @"(?:\n|^)(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z)",
        RegexOptions.Compiled);

    /// <summary>Size of the read buffer.</summary>
    private const int ReadChunkChars = 4096;

    /// <summary>
    /// Pause before the first reopen of a log stream that ended before the run logged anything. Each further reopen
    /// doubles it up to <see cref="EmptyStreamMaxRetryMillis"/>.
    /// </summary>
    private const int EmptyStreamInitialRetryMillis = 500;

    /// <summary>Longest pause between reopens of an empty log stream.</summary>
    private const int EmptyStreamMaxRetryMillis = 5_000;

    /// <summary>
    /// Pause before reopening a log stream that broke off after it had delivered data. A stream that has carried no data
    /// for several minutes is cut off even though the run goes on, while the stream of a finished log ends without an error.
    /// </summary>
    private const int BrokenStreamReopenMillis = 1_000;

    private readonly LogClient _logClient;
    private readonly Action<string> _toLog;
    private readonly DateTimeOffset? _since;
    private readonly object _lock = new();

    // Written by the redirection task and read through LastRedirectedAt, so both use _lock.
    private DateTimeOffset? _lastRedirectedAt;

    // How many redirected messages carry _lastRedirectedAt. Several messages can share a millisecond.
    private int _redirectedAtLastTimestamp;

    // A reopened stream replays the messages before _replayedUntil, and the first _replaySkipCount messages at it.
    private DateTimeOffset? _replayedUntil;
    private int _replaySkipCount;

    private bool _receivedData;
    private CancellationTokenSource? _cts;
    private Task? _streamingTask;

    internal StreamedLog(LogClient logClient, Action<string> toLog, DateTimeOffset? since)
    {
        _logClient = logClient;
        _toLog = toLog;
        _since = since;
    }

    /// <summary>
    /// The timestamp of the last redirected log message, or <c>null</c> if nothing has been redirected yet. To continue the
    /// redirection after a restart, pass it as <c>since</c> to <see cref="RunClient.GetStreamedLog(Action{string}, DateTimeOffset?)"/>.
    /// Messages logged at exactly that time are redirected again, and passing one millisecond later could skip messages that
    /// share that millisecond but were not redirected yet.
    /// </summary>
    public DateTimeOffset? LastRedirectedAt
    {
        get
        {
            lock (_lock)
            {
                return _lastRedirectedAt;
            }
        }
    }

    /// <summary>
    /// Pass this as the <c>log</c> argument of <c>ActorClient.CallAsync</c> or <c>TaskClient.CallAsync</c> to write the run's
    /// log to the standard output with the prefix <c>&lt;Actor name&gt; runId:&lt;id&gt; -&gt; </c>, as the reference client
    /// does by default. Only <c>CallAsync</c> recognizes it; <see cref="RunClient.GetStreamedLog(Action{string}, bool)"/> uses a sink as it is, so
    /// use <see cref="CreatePrefixedSink"/> there.
    /// </summary>
    public static readonly Action<string> DefaultConsole = static message => Console.Out.WriteLine(message);

    /// <summary>
    /// Creates a sink that writes each message on one line with the prefix <c>&lt;Actor name&gt; runId:&lt;id&gt; -&gt; </c>,
    /// for a run that is already known (<see cref="RunClient.GetStreamedLog(Action{string}, bool)"/>).
    /// </summary>
    /// <param name="runId">The run ID shown in the prefix.</param>
    /// <param name="actorName">The Actor name shown in the prefix; omitted when <c>null</c> or empty.</param>
    /// <param name="writer">Where the lines are written (default: the standard output).</param>
    public static Action<string> CreatePrefixedSink(string runId, string? actorName = null, TextWriter? writer = null)
    {
        var name = string.IsNullOrEmpty(actorName) ? "runId:" + runId : actorName + " runId:" + runId;
        var prefix = name + " -> ";
        return message => (writer ?? Console.Out).WriteLine(prefix + message);
    }

    /// <summary>Starts redirecting the log on a background task. Throws if already started.</summary>
    public void Start()
    {
        lock (_lock)
        {
            if (_streamingTask is not null)
            {
                throw new InvalidOperationException("Log streaming is already active.");
            }

            _receivedData = false;
            _cts = new CancellationTokenSource();
            _streamingTask = StreamLogAsync(_cts.Token);
        }
    }

    /// <summary>Stops redirecting and waits for the background task to drain. A no-op if not started.</summary>
    public async Task StopAsync()
    {
        Task? task;
        CancellationTokenSource? cts;
        lock (_lock)
        {
            task = _streamingTask;
            cts = _cts;
            _streamingTask = null;
            _cts = null;
        }

        if (task is null || cts is null)
        {
            return;
        }

        cts.Cancel();
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected: cancellation stops the redirection.
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    /// <summary>
    /// Opens the log stream and redirects it until it ends or redirection stops. The API serves the log of a run that has
    /// not logged anything yet as an empty stream that ends at once, so the stream is reopened until the first bytes arrive.
    /// A stream that broke off after it had delivered data is reopened too. A stream that ends without an error after
    /// delivering data carried the whole log of a finished run.
    /// </summary>
    private async Task StreamLogAsync(CancellationToken cancellationToken)
    {
        var buffer = new StringBuilder();
        var retryMillis = EmptyStreamInitialRetryMillis;

        try
        {
            while (true)
            {
                // _logClient is the run's or build's nested client, which throws on a 404 instead of returning null.
                using var stream = (await _logClient.StreamAsync(new LogOptions { Raw = true }, cancellationToken).ConfigureAwait(false))!;
                var brokeOff = await RedirectLogStreamAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                if (_receivedData && !brokeOff)
                {
                    break;
                }

                if (_receivedData)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(BrokenStreamReopenMillis), cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    // Otherwise the log of a run still queued when streaming started would never be redirected.
                    await Task.Delay(TimeSpan.FromMilliseconds(retryMillis), cancellationToken).ConfigureAwait(false);
                    retryMillis = Math.Min(retryMillis * 2, EmptyStreamMaxRetryMillis);
                }
            }
        }
        catch (OperationCanceledException) when (!_receivedData)
        {
            // Stopped before the run logged anything (for example it was queued): fetch whatever log exists in one plain request.
            // Best effort, so a failure must not turn a clean stop into an exception.
            try
            {
                var content = await _logClient.GetAsync(new LogOptions { Raw = true }, CancellationToken.None).ConfigureAwait(false);
                buffer.Append(content);
            }
            catch (Exception)
            {
                // Leave the buffer as it is; the log is not redirected for this stop.
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // As in the reference client, a failure the redirection cannot recover from ends it without failing the caller,
            // because CallAsync stops the redirection after the run has finished.
            WarnRedirectionStopped(ex);

            // Nothing in the buffer is worth redirecting after an unrecoverable error, and when the sink failed in the middle of
            // a flush the buffer still holds the messages before the failing one, which the flush below would repeat.
            buffer.Clear();
        }
        finally
        {
            // Emit what is left: a message without a trailing newline, or the fallback fetched above.
            try
            {
                FlushMessages(buffer, flushRemainder: true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                WarnRedirectionStopped(ex);
            }
        }
    }

    private static void WarnRedirectionStopped(Exception ex)
        => Console.Error.WriteLine("Log redirection stopped due to error: " + ex.Message);

    /// <summary>
    /// Redirects one log stream until it ends. Returns whether it broke off and has to be opened again. A reopened stream
    /// replays the log from its start, because the API cannot continue a stream from a given point.
    /// </summary>
    private async Task<bool> RedirectLogStreamAsync(Stream stream, StringBuilder buffer, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var chunk = new char[ReadChunkChars];
        try
        {
            int read;
            while ((read = await reader.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken).ConfigureAwait(false)) > 0)
            {
                _receivedData = true;
                buffer.Append(chunk, 0, read);
                FlushMessages(buffer, flushRemainder: false);
            }

            return false;
        }
        catch (Exception ex) when (_receivedData && !cancellationToken.IsCancellationRequested && ex is IOException or HttpRequestException)
        {
            // A transport failure after data means the connection was cut, not that the log ended.
            if (!ReplayCaughtUp())
            {
                // The reopened stream broke off again before it got as far as the stream before it. Reopening it again could
                // replay the same part forever, so redirection ends with the warning of StreamLogAsync.
                throw;
            }

            // The last message in the buffer may be incomplete. The reopened stream replays it.
            buffer.Clear();
            lock (_lock)
            {
                _replayedUntil = _lastRedirectedAt;
                _replaySkipCount = _redirectedAtLastTimestamp;
            }

            return true;
        }
    }

    /// <summary>Whether the current stream got at least as far as the stream before it.</summary>
    private bool ReplayCaughtUp()
    {
        lock (_lock)
        {
            return _replayedUntil is null || _replaySkipCount == 0;
        }
    }

    /// <summary>Whether a message of a reopened stream was already redirected before the stream was reopened.</summary>
    private bool IsReplayed(DateTimeOffset logTime)
    {
        lock (_lock)
        {
            if (_replayedUntil is null)
            {
                return false;
            }

            if (logTime < _replayedUntil)
            {
                return true;
            }

            if (logTime == _replayedUntil && _replaySkipCount > 0)
            {
                _replaySkipCount--;
                return true;
            }

            _replayedUntil = null;
            return false;
        }
    }

    private void RememberRedirected(DateTimeOffset logTime)
    {
        lock (_lock)
        {
            if (logTime == _lastRedirectedAt)
            {
                _redirectedAtLastTimestamp++;
            }
            else
            {
                _lastRedirectedAt = logTime;
                _redirectedAtLastTimestamp = 1;
            }
        }
    }

    /// <summary>
    /// Emits every complete message in <paramref name="buffer"/>. A message runs from one timestamp to the next; the last
    /// one is complete only with <paramref name="flushRemainder"/> (the stream ended), otherwise it stays in the buffer.
    /// </summary>
    private void FlushMessages(StringBuilder buffer, bool flushRemainder)
    {
        var text = buffer.ToString();
        var matches = MessageMarker.Matches(text);
        if (matches.Count == 0)
        {
            if (flushRemainder)
            {
                EmitMessage(text, timestamp: null);
                buffer.Clear();
            }

            return;
        }

        var completeCount = flushRemainder ? matches.Count : matches.Count - 1;
        for (var i = 0; i < completeCount; i++)
        {
            var start = matches[i].Groups[1].Index;
            var end = i + 1 < matches.Count ? matches[i + 1].Groups[1].Index : text.Length;
            EmitMessage(text.Substring(start, end - start), matches[i].Groups[1].Value);
        }

        if (flushRemainder)
        {
            buffer.Clear();
        }
        else
        {
            var lastStart = matches[matches.Count - 1].Groups[1].Index;
            buffer.Clear();
            buffer.Append(text, lastStart, text.Length - lastStart);
        }
    }

    /// <summary>
    /// Writes one message to the sink. Blank messages are dropped, and so are messages that a reopened stream replays and
    /// messages older than <c>since</c>.
    /// </summary>
    private void EmitMessage(string message, string? timestamp)
    {
        DateTimeOffset? logTime = null;
        if (timestamp is not null
            && DateTimeOffset.TryParse(
                timestamp,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed))
        {
            logTime = parsed;
            if (IsReplayed(parsed) || (_since is not null && parsed < _since.Value))
            {
                return;
            }
        }

        var trimmed = message.Trim();
        if (trimmed.Length > 0)
        {
            _toLog(trimmed);
            if (logTime is not null)
            {
                RememberRedirected(logTime.Value);
            }
        }
    }
}
