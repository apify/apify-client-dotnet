using Apify.Client.Internal;

namespace Apify.Client.Options;

/// <summary>The filters that <see cref="StoreListOptions"/> and <see cref="StoreSearchOptions"/> share.</summary>
public abstract class StoreFilterOptions
{
    /// <summary>The API's maximum <c>limit</c> while <see cref="IncludeInputSchema"/> is set.</summary>
    public const int MaxPageLimitWithInputSchema = 10;

    // Only the two options classes of this assembly derive from it.
    internal StoreFilterOptions()
    {
    }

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

    /// <summary>
    /// By default, results leave out Actors that are not safe to run automatically, such as Actors of developers who have
    /// not passed KYC or full-permission Actors without a large user base. <c>true</c> includes them.
    /// </summary>
    public bool? IncludeUnrunnableActors { get; init; }

    /// <summary>
    /// Include each Actor's <c>inputSchema</c>, a compact form of the input schema of its default build (property types and
    /// required properties). The API rejects a <c>limit</c> above <see cref="MaxPageLimitWithInputSchema"/>
    /// with a <c>400</c> error, so a call with a larger <c>Limit</c> fails.
    /// </summary>
    public bool? IncludeInputSchema { get; init; }

    /// <summary>
    /// The shape of the response. <c>full</c> (default) is the complete response. <c>agent</c> is a reduced field set for
    /// LLM consumers: <c>id</c>, <c>title</c>, <c>name</c>, <c>username</c>, <c>description</c>, <c>notice</c>, <c>badge</c>,
    /// <c>categories</c>, and minimal <c>stats</c>.
    /// </summary>
    public string? ResponseFormat { get; init; }

    internal void AppendFilters(QueryParams q)
    {
        q.AddString("category", Category)
            .AddString("username", Username)
            .AddString("pricingModel", PricingModel)
            .AddBool("includeUnrunnableActors", IncludeUnrunnableActors)
            .AddBool("includeInputSchema", IncludeInputSchema)
            .AddString("responseFormat", ResponseFormat);
    }
}
