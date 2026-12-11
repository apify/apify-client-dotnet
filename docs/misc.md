# Store, users and logs

> Snippets below run inside an `async` context. `ImplicitUsings` is disabled in this repository, so all
> `using` directives (including `System`) are shown explicitly and must precede any statements.

## Apify Store: `client.Store()`

Browse and search public Actors in [Apify Store](https://apify.com/store). The API serves the Store in two
ways, and the client has one set of methods for each.

- `ListAsync(StoreListOptions? options = null)` → `PaginationList<ActorStoreListItem>` (one page, in Store order).
- `IterateAsync(StoreListOptions? options = null)` → `IAsyncEnumerable<ActorStoreListItem>` (lazy, all pages;
  `Limit` caps the total number of Actors yielded and `ChunkSize` sets the page size).
- `SearchAsync(StoreSearchOptions options)` → `StoreSearchResult`: the Actors that match a query best, by relevance.

`StoreListOptions` and `StoreSearchOptions` share the filters `Category`, `Username`, `PricingModel`,
`IncludeUnrunnableActors`, `IncludeInputSchema`, and `ResponseFormat`. `StoreListOptions` fields:

| Field | Type | Description |
|---|---|---|
| `Offset` | `int?` | Number of Actors to skip from the start. |
| `Limit` | `int?` | Maximum number of Actors to return (for `IterateAsync`, in total across all pages). The API's maximum is 1000. |
| `ChunkSize` | `int?` | Page size used by `IterateAsync` (positive; the smaller of this and the remaining `Limit` is requested per call). Never sent to the API. |
| `Category` | `string?` | Restrict results to Store category IDs, comma-separated and case-insensitive (for example `AI_AND_ML,ECOMMERCE`); an Actor has to match all of them. An unknown category fails with a `400` error. |
| `Username` | `string?` | Restrict results to a given owner's Actors. |
| `PricingModel` | `string?` | Filter by pricing model (`FREE`, `PRICE_PER_DATASET_ITEM`, `PAY_PER_EVENT`; the rental model `FLAT_PRICE_PER_MONTH` is no longer supported). |
| `IncludeUnrunnableActors` | `bool?` | Include Actors that are not safe to run automatically, such as Actors of developers who have not passed KYC or full-permission Actors without a large user base. They are left out by default. |
| `IncludeInputSchema` | `bool?` | Include each Actor's compact `inputSchema` (read it with `Get("inputSchema")`). The API rejects a `limit` above 10 with a `400` error, so `ListAsync` with a larger `Limit` fails, and iteration requests pages of at most 10. |
| `ResponseFormat` | `string?` | `full` (default) returns the complete response. `agent` returns a reduced field set for LLM consumers: `id`, `title`, `name`, `username`, `description`, `notice`, `badge`, `categories`, and minimal `stats`. |

The API answers a search with one page of at most 100 Actors, ordered by relevance. It ignores `offset`, and it
reports the number of Actors returned as the total. A search therefore cannot be paged or iterated, and
`SearchAsync` makes one request. It throws `ArgumentException` for a missing or empty `Search` and
`ArgumentOutOfRangeException` for a zero or negative `Limit`, before sending any request.

`StoreSearchOptions` has `Search` (required), `Limit` (the API's default and maximum is 100), and the shared filters.
With `IncludeInputSchema` the API rejects a `Limit` above 10 with a `400` error. `StoreSearchResult` has `Items`
(best match first) and `Limit`, the number of Actors the API allowed. When `Items` holds that many, more Actors may
match, so narrow the query with a more specific `Search` or with the filters.

```csharp
using System;
using Apify.Client;
using Apify.Client.Options;

var client = new ApifyClient("my-api-token");
var result = await client.Store().SearchAsync(new StoreSearchOptions { Search = "crawler", Limit = 50 });
foreach (var item in result.Items)
{
    Console.WriteLine(item.Name);
}
```

## Users: `client.Me()` / `client.User(id)`

- `GetAsync()` → `User?`. For `Me()` the raw payload includes private account details
  (`ToJsonObject()`); `User(id)` returns the public profile, plus the private details when the token belongs to
  that account or impersonates it (a token with limited permissions never gets them). The API can instead return
  the reduced user object that Apify Proxy reads (the specification does not say when). Then `Id` and `Username`
  are `null`, and `plan.availableProxyGroups`, `effectivePlatformFeatures`, and `isPaying` are read via
  `ToJsonObject()`.
- `MonthlyUsageAsync(string? date = null)` → `JsonObject` (`date` is `YYYY-MM-DD`, and `null` reports the
  current month).
- `LimitsAsync()` → `JsonObject` / `UpdateLimitsAsync(object newLimits)`. The update takes `maxMonthlyUsageUsd` (the hard
  limit on the monthly platform usage in USD) and `dataRetentionDays` (how long unnamed storages and Actor runs are
  kept; on the Free plan the 10 most recent runs are kept for up to 4 months, and paid plans can keep data for
  longer or limit it).

The usage and limits methods work on `Me()` and on `User(id)` with the account's ID or username, but only for
your own account or the organization your API token belongs to. API tokens with limited permissions cannot
use the by-ID form (`Me()` is not affected), and updating an organization's limits also needs the permission to
manage it.

```csharp
using System;
using Apify.Client;

var client = new ApifyClient("my-api-token");
var me = await client.Me().GetAsync();
Console.WriteLine(me?.Username);
var usage = await client.Me().MonthlyUsageAsync();

// Any user's public profile by id (no private fields).
var otherUser = await client.User("some-user-id").GetAsync();
Console.WriteLine(otherUser?.Username);
```

## Logs: `client.Log(buildOrRunId)`

- `GetAsync(LogOptions? options = null)` → `string?` (buffered; `null` if the log does not exist).
- `GetBytesAsync(LogOptions? options = null)` → `byte[]?`: the same buffered fetch as `GetAsync`, as raw
  bytes instead of a decoded string (for a log that is not necessarily valid UTF-8 text).
- `StreamAsync(LogOptions? options = null)` → `Stream?` (live; `null` if the log does not exist). Also
  `client.Run(id).GetStreamedLogAsync()`.

Addressed by its own id (`client.Log(buildOrRunId)`) as above, a missing log resolves to `null`. Reached
through a run or build instead (`client.Run(id).Log()`, `client.Build(id).Log()`), a 404 is ambiguous (the
run or build itself may be missing), so `GetAsync` and `GetBytesAsync` throw an `ApifyApiException` there instead.

`LogOptions` fields: `Raw` (`bool?`, return the unprocessed log rather than the parsed form) and
`Download` (`bool?`, request a download `Content-Disposition`).

```csharp
using System;
using System.IO;
using Apify.Client;
using Apify.Client.Options;

var client = new ApifyClient("my-api-token");
var log = await client.Log("some-run-id").GetAsync(new LogOptions { Raw = true });
Console.WriteLine(log);

// Read a run's raw live log as a stream (the low-level alternative to GetStreamedLog's sink redirection).
await using var logStream = await client.Run("some-run-id").GetStreamedLogAsync();
using var reader = new StreamReader(logStream);
Console.WriteLine(await reader.ReadToEndAsync());
```
