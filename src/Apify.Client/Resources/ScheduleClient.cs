using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using Apify.Client.Internal;
using Apify.Client.Models;

namespace Apify.Client.Resources;

/// <summary>A client for a specific schedule (<c>/v2/schedules/{scheduleId}</c>).</summary>
public sealed class ScheduleClient
{
    private readonly ResourceContext _ctx;

    internal ScheduleClient(HttpClientCore http, string baseUrl, string id)
    {
        _ctx = ResourceContext.Single(http, baseUrl, "schedules", id);
    }

    /// <summary>Fetches the schedule, or <c>null</c> if it does not exist.</summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    public async Task<Schedule?> GetAsync(CancellationToken cancellationToken = default)
    {
        var data = await _ctx.GetResourceAsync("", new QueryParams(), RequestTier.Short, cancellationToken).ConfigureAwait(false);
        return data is JsonObject obj ? new Schedule(obj) : null;
    }

    /// <summary>Updates the schedule with the given fields and returns the updated object.</summary>
    /// <param name="newFields">Any JSON-serializable set of fields to update.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    public async Task<Schedule> UpdateAsync(object newFields, CancellationToken cancellationToken = default)
    {
        return new Schedule(await _ctx.UpdateResourceAsync("", newFields, RequestTier.Short, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Deletes the schedule.</summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    public Task DeleteAsync(CancellationToken cancellationToken = default) => _ctx.DeleteResourceAsync("", RequestTier.Short, cancellationToken);

    /// <summary>Fetches the schedule's invocation log, one entry per invocation (up to 1,000). Throws if the schedule does not exist.</summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    public async Task<IReadOnlyList<ScheduleLogEntry>> GetLogAsync(CancellationToken cancellationToken = default)
    {
        var data = await _ctx.GetDataArrayRequiredAsync("log", new QueryParams(), RequestTier.Medium, cancellationToken).ConfigureAwait(false);
        return data.OfType<JsonObject>().Select(entry => new ScheduleLogEntry(entry)).ToList();
    }

    /// <summary>
    /// Returns this client with the timeout of every subsequent call set to <paramref name="timeout"/>, overriding the
    /// tier default (see "Timeout tiers" in docs/README.md). <see cref="TimeSpan.Zero"/> means no timeout. A value above
    /// <see cref="ApifyClientOptions.TimeoutSecs"/> is capped at it.
    /// </summary>
    /// <param name="timeout">The timeout to use for every call made through this client.</param>
    public ScheduleClient WithTimeout(TimeSpan timeout)
    {
        _ctx.WithTimeout(timeout);
        return this;
    }
}
