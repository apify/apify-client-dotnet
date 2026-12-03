using System;
using Apify.Client.Internal;

namespace Apify.Client.Options;

/// <summary>
/// Options for listing/iterating the Apify Store in Store order (<c>GET /v2/store</c>). To find Actors by a text query, use
/// <see cref="StoreSearchOptions"/> with <c>StoreCollectionClient.SearchAsync</c>.
/// </summary>
public sealed class StoreListOptions
{
    /// <summary>Number of Actors to skip.</summary>
    public int? Offset { get; init; }

    /// <summary>
    /// Maximum number of Actors to return (when iterating, in total across all pages). The API's default and maximum page
    /// size is 1000, and it reduces a larger value to that.
    /// </summary>
    public int? Limit { get; init; }

    /// <summary>
    /// Maximum items requested per API call when iterating, which must be positive. It sizes the pages and is never sent to
    /// the API; the page size is the smaller of this and the remaining <c>Limit</c>. Defaults to the API's page size.
    /// </summary>
    public int? ChunkSize { get; init; }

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
    /// Include each Actor's <c>inputSchema</c>, a compact form of the input schema of its default build (property types and
    /// required properties). The API rejects a <c>limit</c> above <see cref="MaxPageLimitWithInputSchema"/> with a <c>400</c>
    /// error, so a call with a larger <c>Limit</c> fails, and iteration requests pages of at most that size.
    /// </summary>
    public bool? IncludeInputSchema { get; init; }

    /// <summary>The API's maximum page size while <see cref="IncludeInputSchema"/> is set.</summary>
    public const int MaxPageLimitWithInputSchema = 10;

    /// <summary>The response format (<c>full</c>, <c>agent</c>).</summary>
    public string? ResponseFormat { get; init; }

    /// <summary>The page size iteration requests: the caller's <see cref="ChunkSize"/>, capped at the API's maximum while the input schema is included.</summary>
    internal int? IterationChunkSize()
        => IncludeInputSchema is true ? Math.Min(ChunkSize ?? MaxPageLimitWithInputSchema, MaxPageLimitWithInputSchema) : ChunkSize;

    internal void AppendTo(QueryParams q)
    {
        q.AddInt("offset", Offset)
            .AddInt("limit", Limit);
        AppendFilters(q, Category, Username, PricingModel, IncludeUnrunnableActors, IncludeInputSchema, ResponseFormat);
    }

    /// <summary>Appends the query parameters that listing and searching share.</summary>
    internal static void AppendFilters(QueryParams q, string? category, string? username, string? pricingModel, bool? includeUnrunnableActors, bool? includeInputSchema, string? responseFormat)
    {
        q.AddString("category", category)
            .AddString("username", username)
            .AddString("pricingModel", pricingModel)
            .AddBool("includeUnrunnableActors", includeUnrunnableActors)
            .AddBool("includeInputSchema", includeInputSchema)
            .AddString("responseFormat", responseFormat);
    }
}
