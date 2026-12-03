using System;
using Apify.Client.Internal;

namespace Apify.Client.Options;

/// <summary>
/// Options for listing or iterating Apify Store in Store order (<c>GET /v2/store</c>). To find Actors by a text query, use
/// <see cref="StoreSearchOptions"/> with <c>StoreCollectionClient.SearchAsync</c>.
/// </summary>
public sealed class StoreListOptions : StoreFilterOptions
{
    // Backs the deprecated SortBy, which AppendTo still sends because the API accepts it for backward compatibility.
    private readonly string? _sortBy;

    /// <summary>The API's maximum page size while <see cref="StoreFilterOptions.IncludeInputSchema"/> is set.</summary>
    public const int MaxPageLimitWithInputSchema = 10;

    /// <summary>Number of Actors to skip.</summary>
    public int? Offset { get; init; }

    /// <summary>
    /// Maximum number of Actors to return (when iterating, in total across all pages). The API's default and maximum page
    /// size is 1000, and it reduces a larger value to that. With <see cref="StoreFilterOptions.IncludeInputSchema"/> the API
    /// rejects a value above <see cref="MaxPageLimitWithInputSchema"/>.
    /// </summary>
    public int? Limit { get; init; }

    /// <summary>
    /// Maximum items requested per API call when iterating, which must be positive. It sizes the pages and is never sent to
    /// the API; the page size is the smaller of this and the remaining <c>Limit</c>. Defaults to the API's page size, and
    /// iteration requests pages of at most <see cref="MaxPageLimitWithInputSchema"/> while the input schema is included.
    /// </summary>
    public int? ChunkSize { get; init; }

    /// <summary>
    /// Deprecated and ignored by the API, which accepts the value for backward compatibility only. Actors come in Store
    /// order. Sort the results on the client for a different order.
    /// </summary>
    [Obsolete("The API ignores sortBy. Actors come in Store order.")]
    public string? SortBy
    {
        get => _sortBy;
        init => _sortBy = value;
    }

    /// <summary>The page size iteration requests: the caller's <see cref="ChunkSize"/>, capped at the API's maximum while the input schema is included.</summary>
    internal int? IterationChunkSize()
        => IncludeInputSchema is true ? Math.Min(ChunkSize ?? MaxPageLimitWithInputSchema, MaxPageLimitWithInputSchema) : ChunkSize;

    internal void AppendTo(QueryParams q)
    {
        q.AddInt("offset", Offset)
            .AddInt("limit", Limit)
            .AddString("sortBy", _sortBy);
        AppendFilters(q);
    }
}
