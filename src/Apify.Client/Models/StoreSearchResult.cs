using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Apify.Client.Models;

/// <summary>
/// The single page of results of a Store search. This result exposes no total, offset, or count, because for a search the
/// API fills them with values that would read as the number of matches and a position to continue from.
/// </summary>
public sealed class StoreSearchResult
{
    private StoreSearchResult(IReadOnlyList<ActorStoreListItem> items, long limit)
    {
        Items = items;
        Limit = limit;
    }

    /// <summary>Builds a result from the decoded paginated response object.</summary>
    /// <param name="data">The decoded response object.</param>
    internal static StoreSearchResult FromData(JsonNode? data)
    {
        var page = PaginationList<ActorStoreListItem>.FromData(data, static d => new ActorStoreListItem(d));
        return new StoreSearchResult(page.Items, page.Limit);
    }

    /// <summary>The Actors matching the query, best match first.</summary>
    public IReadOnlyList<ActorStoreListItem> Items { get; }

    /// <summary>
    /// The maximum number of Actors the API allowed in this result: the requested limit, or the API's maximum when none or
    /// a larger one was requested. When <see cref="Items"/> holds that many, more Actors may match the query than were
    /// returned, so narrow it with a more specific query or with the filters.
    /// </summary>
    public long Limit { get; }
}
