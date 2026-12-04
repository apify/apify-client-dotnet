using Apify.Client.Internal;

namespace Apify.Client.Options;

/// <summary>
/// Options for searching Apify Store (<c>GET /v2/store</c> with a search query). The API answers a search with one page
/// of at most 100 Actors, ordered by relevance, and ignores <c>offset</c>, so there is no offset, chunk size, or iteration.
/// To go through the whole Store, use <see cref="StoreListOptions"/> with <c>StoreCollectionClient.IterateAsync</c>.
/// </summary>
public sealed class StoreSearchOptions : StoreFilterOptions
{
    /// <summary>Text to search for. Required, and it must not be empty, because the API answers an empty search with the Store listing.</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Maximum number of Actors to return, which must be positive. The API's default and maximum is 100, and it reduces a
    /// larger value to that. While <see cref="StoreFilterOptions.IncludeInputSchema"/> is set, the API rejects a value above
    /// <see cref="StoreFilterOptions.MaxPageLimitWithInputSchema"/> with a <c>400</c> error.
    /// </summary>
    public int? Limit { get; init; }

    internal void AppendTo(QueryParams q)
    {
        q.AddString("search", Search)
            .AddInt("limit", Limit);
        AppendFilters(q);
    }
}
