using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Apify.Client.Tests.Unit;

[Trait("Category", "Unit")]
[Collection(ProcessConsoleTests.Name)]
public sealed class StreamedLogTests
{
    private const string LogBody =
        "2024-01-02T03:04:05.678Z first message\n" +
        "2024-01-02T03:04:06.789Z second message\n" +
        "2024-01-02T03:04:07.890Z third message\n";

    private static ApifyClient Client(MockTransport transport) => new(new ApifyClientOptions
    {
        Token = "t",
        MinDelayBetweenRetriesMillis = 1,
        TimeoutSecs = 5,
        HttpTransport = transport,
    });

    private static async Task<List<string>> CollectAsync(ApifyClient client, bool fromStart)
    {
        var messages = new List<string>();
        var streamedLog = client.Run("run1").GetStreamedLog(
            m =>
            {
                lock (messages)
                {
                    messages.Add(m);
                }
            },
            fromStart);

        streamedLog.Start();
        // The mock returns a finite stream, so the background task drains and completes on its own; poll
        // until it has, then stop (which awaits the already-finished task).
        for (var i = 0; i < 200; i++)
        {
            await Task.Delay(5);
            lock (messages)
            {
                if (messages.Count >= 3)
                {
                    break;
                }
            }
        }

        await streamedLog.StopAsync();
        return messages;
    }

    [Fact]
    public async Task RedirectsEachCompleteMessageToSink()
    {
        var transport = new MockTransport().QueueResponse(200, LogBody);
        var messages = await CollectAsync(Client(transport), fromStart: true);

        Assert.Equal(3, messages.Count);
        Assert.StartsWith("2024-01-02T03:04:05.678Z", messages[0], StringComparison.Ordinal);
        Assert.Contains("first message", messages[0], StringComparison.Ordinal);
        Assert.Contains("third message", messages[2], StringComparison.Ordinal);

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actor-runs/run1/log", uri, StringComparison.Ordinal);
        Assert.Contains("stream=1", uri, StringComparison.Ordinal);
        Assert.Contains("raw=1", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FromStartFalseSkipsMessagesOlderThanCreation()
    {
        // All log lines are timestamped in the past, so with fromStart=false they are all filtered out.
        var transport = new MockTransport().QueueResponse(200, LogBody);
        var messages = new List<string>();
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(
            m =>
            {
                lock (messages)
                {
                    messages.Add(m);
                }
            },
            fromStart: false);

        streamedLog.Start();
        await streamedLog.StopAsync();

        lock (messages)
        {
            Assert.Empty(messages);
        }
    }

    [Fact]
    public async Task StartTwiceThrows()
    {
        var transport = new MockTransport().QueueResponse(200, LogBody);
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(_ => { });
        streamedLog.Start();
        Assert.Throws<InvalidOperationException>(() => streamedLog.Start());
        await streamedLog.StopAsync();
    }

    [Fact]
    public async Task ReopensStreamWhenTheFirstAttemptEndsEmptyBeforeTheRunHasLoggedAnything()
    {
        // Regression test, as a reference client bug fix: a run that has not logged anything (for example it is queued) is served
        // as an empty stream that closes at once. StreamedLog must reopen it instead of dropping what the run logs later.
        var transport = new MockTransport()
            .QueueResponse(200, string.Empty)
            .QueueResponse(200, LogBody);

        var messages = new List<string>();
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(
            m =>
            {
                lock (messages)
                {
                    messages.Add(m);
                }
            });

        streamedLog.Start();
        for (var i = 0; i < 200; i++)
        {
            await Task.Delay(25);
            lock (messages)
            {
                if (messages.Count >= 3)
                {
                    break;
                }
            }
        }

        await streamedLog.StopAsync();

        Assert.Equal(3, messages.Count);
        Assert.Equal(2, transport.CallCount);
    }

    [Fact]
    public async Task StoppingBeforeAnyBytesArriveFallsBackToAOneShotGet()
    {
        // Regression test: a stop() during the empty-stream backoff must still redirect the log with one plain GET.
        var transport = new MockTransport()
            .QueueResponse(200, string.Empty) // first stream attempt: empty, closes at once
            .QueueResponse(200, LogBody); // fallback plain GET once stopped

        var messages = new List<string>();
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(
            m =>
            {
                lock (messages)
                {
                    messages.Add(m);
                }
            });

        streamedLog.Start();
        // Give the first (empty) stream attempt time to complete and enter its backoff wait before stopping.
        await Task.Delay(100);
        await streamedLog.StopAsync();

        Assert.Equal(3, messages.Count);
        Assert.Equal(2, transport.CallCount);
    }

    private const int PollAttempts = 400;
    private const int PollDelayMillis = 10;

    private static async Task WaitForCallsAsync(MockTransport transport, int expectedCalls)
    {
        // A reopen follows a one-second pause, so wait for the request and then give the redirection a moment to finish.
        for (var i = 0; i < PollAttempts && transport.CallCount < expectedCalls; i++)
        {
            await Task.Delay(PollDelayMillis * 10);
        }

        await Task.Delay(PollDelayMillis * 5);
    }

    private static async Task<StreamedLog> StartAsync(MockTransport transport, List<string> messages, int expectedCount, DateTimeOffset? since = null)
    {
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(
            m =>
            {
                lock (messages)
                {
                    messages.Add(m);
                }
            },
            since);
        streamedLog.Start();
        for (var i = 0; i < PollAttempts; i++)
        {
            await Task.Delay(PollDelayMillis);
            lock (messages)
            {
                if (messages.Count >= expectedCount)
                {
                    break;
                }
            }
        }

        return streamedLog;
    }

    [Fact]
    public async Task ReopensAStreamThatBrokeOffAndSkipsTheMessagesAlreadyRedirected()
    {
        // The first stream is cut after two complete messages and an incomplete third. The reopened stream replays the whole
        // log, so the two redirected messages must not repeat and the cut-off one must arrive complete.
        var transport = new MockTransport()
            .QueueStreamBrokenAfter(
                "2024-01-02T03:04:05.678Z first message\n" +
                "2024-01-02T03:04:06.789Z second message\n" +
                "2024-01-02T03:04:07.890Z thi")
            .QueueResponse(200, LogBody + "2024-01-02T03:04:08.900Z fourth message\n");

        var messages = new List<string>();
        var streamedLog = await StartAsync(transport, messages, expectedCount: 4);
        await streamedLog.StopAsync();

        Assert.Equal(
            new[]
            {
                "2024-01-02T03:04:05.678Z first message",
                "2024-01-02T03:04:06.789Z second message",
                "2024-01-02T03:04:07.890Z third message",
                "2024-01-02T03:04:08.900Z fourth message",
            },
            messages);
        Assert.Equal(2, transport.CallCount);
    }

    [Fact]
    public async Task ReopenedStreamSkipsOnlyAsManyMessagesAsItRedirectedAtASharedTimestamp()
    {
        // Two messages share one millisecond and only the first was redirected before the cut.
        var transport = new MockTransport()
            .QueueStreamBrokenAfter(
                "2024-01-02T03:04:05.678Z first\n" +
                "2024-01-02T03:04:06.789Z second a\n" +
                "2024-01-02T03:04:06.789Z sec")
            .QueueResponse(
                200,
                "2024-01-02T03:04:05.678Z first\n" +
                "2024-01-02T03:04:06.789Z second a\n" +
                "2024-01-02T03:04:06.789Z second b\n" +
                "2024-01-02T03:04:07.890Z third\n");

        var messages = new List<string>();
        var streamedLog = await StartAsync(transport, messages, expectedCount: 4);
        await streamedLog.StopAsync();

        Assert.Equal(4, messages.Count);
        Assert.Equal("2024-01-02T03:04:06.789Z second b", messages[2]);
    }

    [Fact]
    public async Task SinceSkipsOlderMessagesAndLastRedirectedAtIsTheNewestRedirected()
    {
        var transport = new MockTransport().QueueResponse(200, LogBody);

        var messages = new List<string>();
        var streamedLog = await StartAsync(transport, messages, expectedCount: 2, since: new DateTimeOffset(2024, 1, 2, 3, 4, 6, 789, TimeSpan.Zero));
        await streamedLog.StopAsync();

        Assert.Equal(new[] { "2024-01-02T03:04:06.789Z second message", "2024-01-02T03:04:07.890Z third message" }, messages);
        Assert.Equal(new DateTimeOffset(2024, 1, 2, 3, 4, 7, 890, TimeSpan.Zero), streamedLog.LastRedirectedAt);
    }

    [Fact]
    public async Task AStreamThatBreaksOffBeforeAnyDataEndsTheRedirectionWithoutFailingStop()
    {
        var transport = new MockTransport().QueueStreamBrokenAfter(string.Empty);

        var streamedLog = Client(transport).Run("run1").GetStreamedLog(_ => { });
        streamedLog.Start();
        await Task.Delay(100);

        await streamedLog.StopAsync();
    }

    [Fact]
    public async Task AFailedReopenEndsTheRedirectionWithoutFailingStop()
    {
        var transport = new MockTransport()
            .QueueStreamBrokenAfter("2024-01-02T03:04:05.678Z first message\n2024-01-02T03:04:06.789Z second")
            .QueueError();

        var messages = new List<string>();
        var streamedLog = await StartAsync(transport, messages, expectedCount: 1);
        await WaitForCallsAsync(transport, 2);
        await streamedLog.StopAsync();

        Assert.Equal(new[] { "2024-01-02T03:04:05.678Z first message" }, messages);
        Assert.Equal(2, transport.CallCount);
    }

    [Fact]
    public async Task AReopenedStreamThatBreaksOffBeforeCatchingUpEndsTheRedirectionWithoutFailingStop()
    {
        var transport = new MockTransport()
            .QueueStreamBrokenAfter("2024-01-02T03:04:05.678Z first message\n2024-01-02T03:04:06.789Z second\n2024-01-02T03:04:07.890Z third")
            .QueueStreamBrokenAfter("2024-01-02T03:04:05.678Z first message\n")
            .QueueResponse(200, LogBody);

        var messages = new List<string>();
        var streamedLog = await StartAsync(transport, messages, expectedCount: 2);
        await WaitForCallsAsync(transport, 2);
        await streamedLog.StopAsync();

        Assert.Equal(new[] { "2024-01-02T03:04:05.678Z first message", "2024-01-02T03:04:06.789Z second" }, messages);
        Assert.Equal(2, transport.CallCount);
    }

    [Fact]
    public async Task ASinkThatAlwaysThrowsDoesNotFailStop()
    {
        var transport = new MockTransport().QueueResponse(200, LogBody);

        var calls = 0;
        var original = Console.Error;
        var warnings = new StringWriter();
        Console.SetError(warnings);
        try
        {
            var streamedLog = Client(transport).Run("run1").GetStreamedLog(_ => throw new InvalidOperationException("sink failed" + ++calls));
            streamedLog.Start();
            await Task.Delay(100);

            await streamedLog.StopAsync();
        }
        finally
        {
            Console.SetError(original);
        }

        Assert.Equal(1, calls);
        Assert.Contains("Log redirection stopped due to error: sink failed1", warnings.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASinkThatThrowsOnceRedirectsNoMessageTwice()
    {
        var transport = new MockTransport().QueueResponse(200, LogBody);

        var messages = new List<string>();
        var failed = false;
        var streamedLog = Client(transport).Run("run1").GetStreamedLog(
            m =>
            {
                if (m.EndsWith("second message", StringComparison.Ordinal) && !failed)
                {
                    failed = true;
                    throw new InvalidOperationException("sink failed");
                }

                messages.Add(m);
            });
        streamedLog.Start();
        await Task.Delay(100);

        await streamedLog.StopAsync();

        Assert.Equal(new[] { "2024-01-02T03:04:05.678Z first message" }, messages);
    }
}
