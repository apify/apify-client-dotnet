using Apify.Client.Internal;

namespace Apify.Client.Options;

/// <summary>
/// Options for searching the Apify Store (<c>GET /v2/store</c> with a search query). The API answers a search with one page
/// of at most 100 Actors, ordered by relevance, and ignores <c>offset</c>, so there is no offset, chunk size, or iteration.
/// To go through the whole Store, use <see cref="StoreListOptions"/> with <c>StoreCollectionClient.IterateAsync</c>.
/// </summary>
public sealed class StoreSearchOptions
{
    /// <summary>Text to search for. Required, and it must not be empty, because the API answers an empty search with the Store listing.</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Maximum number of Actors to return, which must be positive. The API's default and maximum is 100, and it reduces a
    /// larger value to that. The API rejects a value above <see cref="StoreListOptions.MaxPageLimitWithInputSchema"/> with a
    /// <c>400</c> error while <see cref="IncludeInputSchema"/> is set.
    /// </summary>
    public int? Limit { get; init; }

    /// <summary>
    /// Filter Actors by category. Accepts one or more category IDs separated by commas, case-insensitive, such as
    /// <c>AI_AND_ML,ECOMMERCE</c>, and an Actor has to match all of them. An unknown category fails with a <c>400</c> error.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>Filter Actors by owner username.</summary>
    public string? Username { get; init; }

    /// <summary>
    /// Filter Actors by pricing model (<c>FREE</c>, <c>PRICE_PER_DATASET_ITEM</c>,
    /// <c>PAY_PER_EVENT</c>). The rental model (<c>FLAT_PRICE_PER_MONTH</c>) is no longer supported.
    /// </summary>
    public string? PricingModel { get; init; }

    /// <summary>Include Actors the current user cannot run.</summary>
    public bool? IncludeUnrunnableActors { get; init; }

    /// <summary>
    /// Include each Actor's <c>inputSchema</c>, a compact form of the input schema of its default build. The API then rejects
    /// a <see cref="Limit"/> above <see cref="StoreListOptions.MaxPageLimitWithInputSchema"/> with a <c>400</c> error.
    /// </summary>
    public bool? IncludeInputSchema { get; init; }

    /// <summary>The response format (<c>full</c>, <c>agent</c>).</summary>
    public string? ResponseFormat { get; init; }

    internal void AppendTo(QueryParams q)
    {
        q.AddString("search", Search)
            .AddInt("limit", Limit);
        StoreListOptions.AppendFilters(q, Category, Username, PricingModel, IncludeUnrunnableActors, IncludeInputSchema, ResponseFormat);
    }
}
