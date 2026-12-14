using System.Text.Json.Nodes;

namespace Apify.Client.Models;

/// <summary>One invocation of a schedule, as listed in the schedule's log.</summary>
public sealed class ScheduleLogEntry : ApifyResource
{
    /// <summary>Wraps a raw schedule log entry.</summary>
    /// <param name="data">The raw decoded log entry.</param>
    public ScheduleLogEntry(JsonObject data)
        : base(data)
    {
    }

    /// <summary>What happened, for example <c>Schedule invoked</c> or the reason the invocation failed.</summary>
    public string? Message => GetString("message");

    /// <summary>The log level, for example <c>INFO</c> or <c>ERROR</c>.</summary>
    public string? Level => GetString("level");

    /// <summary>When the invocation happened (ISO 8601 date-time).</summary>
    public string? CreatedAt => GetString("createdAt");
}
