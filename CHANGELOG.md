# Changelog

## 0.13.0

- Updated to the Apify OpenAPI specification `v2-2026-12-17T150442Z`.
- Added `Actor.IsListed`, `ListedAt`, and `DelistedAt` for the Apify Store listing state.
- Documented that `Build.Changelog` is deprecated in favor of the `changelog` of `Build.ActorDefinition`.

## 0.12.0

- Updated to the Apify OpenAPI specification `v2-2026-12-11T143942Z`.
- **Breaking:** `ScheduleClient.GetLogAsync` returns `IReadOnlyList<ScheduleLogEntry>` (`Message`, `Level`, `CreatedAt`)
  instead of the raw response text.
- Documented `maxMonthlyUsageUsd` and `dataRetentionDays` for `UserClient.UpdateLimitsAsync`.

## 0.11.0

- Updated to the Apify OpenAPI specification `v2-2026-12-03T122505Z`: regenerated the embedded
  response schemas (more nullable fields, reduced `stats` of a Store Actor).
- Added `ActorStoreListItem.UserFullName`, `Description`, `Categories`, `IsVerified`, and `Stats`.
- Added `StoreCollectionClient.SearchAsync`, `StoreSearchOptions`, and `StoreSearchResult` for the Store search, which
  the API answers with one page of at most 100 Actors and cannot be paged.
- **Breaking:** removed `StoreListOptions.Search` (use `SearchAsync`), `AllowsAgenticUsers` (no longer in the
  specification), and `SortBy` (the API ignores it; Actors come in Store order, so sort the results on the client).
  `IterateAsync` no longer searches.
- Added `RunClient.GetStreamedLog(toLog, since)` and `StreamedLog.LastRedirectedAt`. A log stream that breaks off
  while the run goes on is reopened, and the redirection continues after the last redirected message.
- An error that a streamed log cannot recover from now ends the redirection with a warning on the standard error
  output instead of failing `StreamedLog.StopAsync` and `CallAsync`.
- Documented that a signed public URL of a dataset or key list grants read access to all of it, and that its options
  only set the default shape of the response.
- `ActorVersionCollectionClient.CreateAsync` and `ActorVersionClient.UpdateAsync` use the `Long` timeout tier.

## 0.10.1

- Updated to the Apify OpenAPI specification `v2-2026-11-18T151559Z`. User responses with the reduced shape that
  Apify Proxy reads (`UserProxyInfo`) no longer fail response validation.
- Documented that `RunClient.MetamorphAsync` needs a client created with the run's own `APIFY_TOKEN`, and added an
  integration test that metamorphs a run this way.
- Pinned the .NET SDK (11.0.100) in `global.json`, which both workflows use, so that the SDK on the runner image
  cannot change between runs. Replaced `Task.WhenAny` with `WaitAsync` in a test helper, which SDK 11 reports as CA2027.
- Documented that `RunClient.ChargeAsync` is called from the run with its `APIFY_TOKEN`, and that
  `RunChargeOptions.RequestId` charges a multi-tenant Server Actor request.
- Documented that Apify Console shows an API token only once, and linked "Develop Server Actors" from
  `Actor.ActorStandby`.

## 0.10.0

- Added `RequestCompression.Zstd` and `ZstdHttpCompressor` (quality 1 to 19, default 3), which compress request
  bodies with `Content-Encoding: zstd`. The client now depends on `ZstdSharp.Port`, because .NET 8 has no zstd
  encoder.
- Added `ActorServerRequestOptions.ParentRequestId`, which `ActorServerClient.RequestAsync` sends as the
  `X-Actor-Request-ID` header, over one passed in `Headers`.
- Documented `zstd` as an accepted `SetRecordOptions.ContentEncoding`, and that `RunChargeOptions.RequestId` is
  ignored by runs of single-tenant Server Actors.
- Shortened the code comments and documentation: removed restated, outdated, and repeated text.
- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-11-09T143926Z` and the project
  version to `0.10.0`; regenerated the embedded response schemas.

## 0.9.0

- Added `ActorClient.Server()`, which returns an `ActorServerClient` for Server Actors (formerly Actor
  Standby): `RequestAsync` sends a request to the Actor's server (token in `X-Apify-Authorization`, any
  response returned, only 429 and 503 retried, no redirects followed), `GetUrlAsync` returns the server URL
  and `GetOpenApiSpecAsync` its OpenAPI specification. New `ActorServerRequestOptions`,
  `ActorServerResponse` and `ActorServerException`. `Content-*` headers of a request reach the server with the
  request body.
- Requests that must not follow redirects set `ApifyRequestOptions.FollowRedirects` to `false`; a custom
  `IHttpTransport` has to honor it. `HttpClientTransport` takes an optional second `HttpClient` with
  automatic redirects disabled for them (it creates one when it creates its own `HttpClient`).
- **Breaking:** `PaginationList<T>.Count` is now the number of entries the API went through for the page, as
  `count` in the reference client, instead of the number of items. On a page from
  `DatasetClient.ListItemsAsync` it is the larger of the rows the API scanned for it
  (`X-Apify-Pagination-Count`) and the items returned, so filters such as `SkipEmpty` or `Clean` can leave it
  above `Items.Count`. On any other list it is the `count` the API reports, which
  exceeds `Items.Count` only where the API drops entries after counting them, as the Store listing does. Use
  `Items.Count` for the number of items: the list's own count (`IReadOnlyCollection<T>.Count`, LINQ's
  `Count()`), enumeration and indexer still cover the items. Offset iteration steps by `Count`, capped at
  the requested limit.
- `CreateItemsPublicUrlAsync` and `CreateKeysPublicUrlAsync` throw `ArgumentOutOfRangeException` before any
  request for a zero or negative `expiresInSecs`, which used to produce a signed URL that had already expired.
  Leave it out for a URL that never expires.
- Documented the page size used when iterating dataset items without `ChunkSize` (the whole dataset in one
  response).
- Added `Actor.StandbyUrl`/`ActorStandby`/`TaggedBuilds`, `Build.ActorDefinition` and
  `ActorVersion.ActorPath` (the Actor's directory inside an uploaded `SOURCE_FILES` or `TARBALL` source).
- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-11-04T151257Z` and the
  project version to `0.9.0`; regenerated the embedded response schemas (`actorPath` on versions and
  builds).

## 0.8.0

- `PushItemsAsync` no longer retries a request that timed out, because the API may already have stored the
  items and a retry would store them twice. It also serializes the items once, without building a document
  tree.
- `ApifyClientOptions.PublicBaseUrl` now defaults to `https://api.apify.com` instead of `BaseUrl`, as in
  the reference client.
- Added `ApifyClient.Stats` (`Statistics`: `Calls`, `Requests`, `RateLimitErrors`).
- Added `ApifyClientOptions.TimeoutLongSecs`, the base of the `Long` timeout tier (default `TimeoutSecs`).
  `TimeoutSecs` stays the overall cap, the reference client's `timeoutMaxSecs`.
- Added `StreamedLog.DefaultConsole`: pass it as `log` to `CallAsync` to redirect the run log to the console
  with the reference client's `<Actor name> runId:<id> -> ` prefix, and `StreamedLog.CreatePrefixedSink` for
  a run that is already known. Documented that omitting `log` does not redirect the run log, unlike the
  reference client.
- `ApifyClient.UserAgent` reports a `User-Agent` entry of `ApifyClientOptions.Headers`.
- `GzipHttpCompressor` throws `ArgumentOutOfRangeException` for an undefined `CompressionLevel`.
- Invalid record keys, request IDs and resource IDs now report the caller's parameter name in the
  `ArgumentException`.
- A batch add with unprocessed requests counts as a rate limit error in `ApifyClient.Stats`, as in the
  reference client.
- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-29T100357Z` and
  the project version to `0.8.0`.
- Regenerated the embedded response schemas; `Schedule.uiState` accepts `null`, which the API returns.
- Added typed accessors: `Build.Changelog`/`ExitCode`/`GitBranchName`/`GitCommitId`,
  `ActorRun.ConsoleUrl`/`Standby` (the Server Actor deployment), `Title` on `Dataset`/`KeyValueStore`/`RequestQueue`/`Webhook`/`Schedule`,
  `Webhook.IsEnabled`/`IsApifyIntegration`, `Schedule.Description`/`UiState`, and
  `RequestQueueRequest.LockByClient`/`HandledAt`.
- Added `RunListOptions.Deployment` (filters Standby runs) and `StoreListOptions.IncludeInputSchema`.
- `UserClient.MonthlyUsageAsync`, `LimitsAsync` and `UpdateLimitsAsync` now also work on `User(id)`.
- Resource ids, record keys and request IDs are percent-encoded; every `/` of a resource id becomes `~`, and
  an empty value or a `.`/`..` segment throws `ArgumentException`.
- `UpdateRequestAsync` throws `ArgumentException` for a request without an `Id`.
- `BatchAddRequestsAsync` serializes each request once and rejects an oversized request before sending
  any batch.
- `PushItemsAsync` throws `ArgumentException` for anything but an object or an array of objects, and sends
  a `string` as serialized JSON.
- Added `ApifyClientOptions.Headers`, headers sent with every request.
- Added `ApifyClientOptions.Compressor`, `HttpCompressor`, `BrotliHttpCompressor` (quality 0 to 11) and
  `GzipHttpCompressor` for a custom compression quality or algorithm.
- Documented that `GetRecordAsync` never parses a record body.
- The integration tests wait up to 90 seconds for a new resource to appear in a listing.

## 0.7.1

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-26T112451Z` and
  the project version to `0.7.1`.
- Regenerated the embedded response schemas: the Actor definition accepts the new optional `title`,
  `description`, `meta`, `output`, `storages.datasets`, `storages.keyValueStore`, `webServerSchema` and
  `webServerMcpPath` properties.
- Documented the run statuses (`SUCCEEDED`, `FAILED`, `ABORTED`, `TIMED-OUT`) that `RunClient.ResurrectAsync`
  accepts.

## 0.7.0

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-20T121847Z` and
  the project version to `0.7.0`.
- Added `RequestId` to `RunChargeOptions`, sent as `requestId` in the charge request body; it identifies
  the Server Actor request being charged (required for multi-tenant Server Actor runs).
- Documented that the rental pricing model (`FLAT_PRICE_PER_MONTH`) is no longer supported and is not an
  accepted `StoreListOptions.PricingModel` filter value.
- Added `InvalidResponseBodyException` (an `ApifyClientException`), thrown when a successful response's
  body is not valid JSON, instead of a raw `System.Text.Json.JsonException`. It is not retried and exposes
  the status code, HTTP method, path and raw body. An error status with an unparsable body keeps throwing
  the `ApifyApiException` for its status code.
- Added `ResponseValidationException` (an `ApifyClientException`), thrown when a successful response does
  not match the schema the OpenAPI specification declares for its operation (missing `data` envelope,
  missing required properties, wrong JSON types, `null` where it is not allowed, a value outside the
  documented format, pattern or range), instead of silently returning `null` or an empty object. The
  exception lists the problems in `Issues`. Unknown properties and enum values are accepted. The schemas
  are embedded and generated by `tools/generate_response_schemas.py`. Matches the reference client's
  `ResponseValidationError`.
- Added `ChunkSize` to `ListOptions`, `StorageListOptions`, `ActorListOptions`, `StoreListOptions`,
  `DatasetListItemsOptions`, `IterateKeysOptions` and `PaginateRequestsOptions`: the page size iterators
  request (the smaller of it and the remaining `Limit`), matching the reference client's `chunkSize`.
  `MaxPageLimit` stays as the older name of the same option. A non-positive `ChunkSize` throws
  `ArgumentOutOfRangeException`.
- Changed `DatasetClient.IterateItemsAsync`: `Limit` now caps the dataset rows read instead of the items
  yielded (so with `Clean`, `SkipEmpty` or `Unwind` the item count differs), matching the reference
  client. Paging advances by the larger of the `X-Apify-Pagination-Count` header and the items returned,
  so a header lagging behind freshly pushed items no longer ends the iteration, and it no longer stops at
  the total an earlier page reported.
- Changed `StoreCollectionClient.IterateAsync`: `Limit` is now a cap on the total number of Actors rather
  than the page size, and, unlike the reference client, paging advances by the response's `count`, so the
  Store dropping Actors the caller cannot run no longer makes it repeat or skip Actors.
- A `Limit` of `0` now means no limit in all offset/limit iterators, and a negative `Offset` or `Limit`
  throws `ArgumentOutOfRangeException` instead of being silently adjusted.
- Nested accessors of a run (`Dataset()`, `KeyValueStore()`, `RequestQueue()`, `Log()`) and of a build
  (`Log()`) now inherit the run's or build's `WithTimeout` override.
- Added a documentation test that compiles every C# snippet in the README and `docs/`.
- Added `RunClient.IterateDatasetItemsAsync` (with `RunIterateDatasetItemsOptions`), which iterates a run's
  default dataset while the run is still producing items, matching the reference client's
  `iterateDatasetItems()`.
- Fixed the webhook integration tests: the API now requires a webhook condition to reference an existing
  Actor ID, so they use the ID of the public `apify/hello-world` Actor instead of a made-up run ID.
- Added integration tests for Actor and task webhook listing, request-queue request update/list and
  dataset item iteration, and narrowed the CA1711 analyzer suppression to the `Queue` suffix.
- Removed the experimental/AI notice from the NuGet package description (it stays in the top-level README).

## 0.6.0

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-19T133704Z` and
  the project version to `0.6.0`.
- Added `ApifyClientException`, a common base class that `ApifyApiException` (and its per-status
  subclasses) and `ApifyTransportException` now extend, matching the reference client's
  `ApifyClientError`. A single `catch (ApifyClientException)` now catches every error this client
  raises for a failed call.
- Added `ContentEncoding` to `SetRecordOptions`, for uploading a key-value-store record that is already
  compressed (`gzip`, `br`, `deflate`): the client sends the bytes as-is and skips its own compression,
  matching the reference client's `setRecord` `contentEncoding` option.
- Added `DatasetClient.StreamItemsAsync`, which downloads a dataset item export as a `Stream` instead
  of buffering it into a `byte[]`, matching the reference client's `downloadItems` `stream` option.
- Added `LogClient.GetBytesAsync`, which fetches a log as raw bytes instead of a decoded string,
  matching the reference client's `log.get` `buffer` option.
- Added `KeyValueStoreClient.IterateKeysAsync` (with a new `IterateKeysOptions`, whose `MaxPageLimit`
  caps the per-page size), an auto-paging iterator over a store's keys, matching the reference client's
  chunked `listKeys()` iteration. `Limit = 0` yields no keys without issuing any request (the API itself
  reads a literal `limit=0` as unbounded, not zero); `Limit` must not be negative and `MaxPageLimit` must
  be positive. Pages continue only while the API returns a non-null `nextExclusiveStartKey`, matching the
  reference client, rather than on `isTruncated` alone.

## 0.5.0

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-08T073338Z` and
  the project version to `0.5.0`.
- Added a `WaitForResources` option to `ActorStartOptions`/`TaskStartOptions`: `ActorClient.StartAsync`/
  `CallAsync` and `TaskClient.StartAsync`/`CallAsync` retry a start rejected with
  `actor-memory-limit-exceeded`/`concurrent-runs-limit-exceeded` every 10 seconds instead of throwing
  immediately. `WaitForResources.UntilAvailable` retries until the run starts; `WaitForResources.For(seconds)`
  bounds the retrying, after which the last error is thrown. Matches the reference client's
  `waitForResources` start option.
- Fixed the auto-paging collection iterators (`IterateAsync` on every collection client) to stop only once
  a page returns no items, instead of once `offset` reached an earlier page's `total`, a stale bound that
  cut the iteration short when the listed collection grew while it ran (e.g. a dataset collection while
  another process created more datasets).
- Fixed `RunClient.WaitForFinishAsync`/`BuildClient.WaitForFinishAsync` to throw `NotFoundException` after
  3 seconds of a run/build id answering 404 continuously, instead of polling it as replica lag for the
  entire (possibly multi-day) `waitSecs` budget.
- Fixed `StreamedLog` (`RunClient.GetStreamedLog`) to reopen the log stream (with growing backoff up to 5s)
  when it ends empty before the run has logged anything, instead of treating that empty stream as the
  run's whole log. Stopping before any bytes have streamed now falls back to one plain log request instead
  of redirecting nothing.
- `WaitForResources.For` now rejects `NaN`/infinite budgets (use `WaitForResources.UntilAvailable` instead
  of `For(double.PositiveInfinity)`).

## 0.4.0

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-10-01T153946Z` and
  the project version to `0.4.0`.
- Added `Build.ImageDigest`, matching the build's new `imageDigest` field in the OpenAPI spec.
- Dropped the now-removed "contact support" sentence from `TaskClient.PublishAsync`'s remarks and
  `docs/tasks.md`, matching the corrected spec wording.
- **Breaking:** added per-status `ApifyApiException` subclasses (`InvalidRequestException` 400,
  `UnauthorizedException` 401, `ForbiddenException` 403, `NotFoundException` 404, `ConflictException`
  409, `RateLimitException` 429, `ServerException` 5xx), matching the reference client's `ApifyApiError`
  subclass hierarchy. Every subclass still satisfies `catch (ApifyApiException)`.
- **Breaking:** a 404 on a resource addressed without its own id (`RunClient.Dataset()`,
  `.KeyValueStore()`, `.RequestQueue()`, `.Log()`, and `BuildClient.Log()`) now throws instead of
  resolving to `null`/no-op, since the ambiguity (the run/build itself, or the nested resource, could
  be missing) made the old `null` misleading. A record/request/log looked up by its own key or id
  (`GetRecordAsync`, `GetRequestAsync`, `client.Log(id)`) is unaffected and still resolves `null` for
  a missing one. Matches the reference client's `catchNotFoundForResourceOrThrow()`.
- **Breaking:** `DatasetClient.GetStatisticsAsync`, `ScheduleClient.GetLogAsync` and
  `TaskClient.GetInputAsync` now throw instead of resolving `null` when their parent resource does not
  exist (return types changed from `JsonObject?`/`string?` to `JsonObject`/`string`), matching the
  reference client.
- **Breaking:** `LogClient.StreamAsync` now returns `Stream?` (`null` for a missing log addressed by
  its own id, matching `GetAsync`) instead of always throwing, and still throws for a run/build-nested
  log client, matching the reference client's corrected behavior.
- Fixed `DatasetClient.IterateItemsAsync` to paginate by the API-reported scanned row count
  (`X-Apify-Pagination-Count`, falling back to the returned item count when the header is absent)
  instead of the number of items a page returned, so a fully filtered page (`Clean`/`SkipEmpty`/
  `SkipHidden`) no longer stalls or re-yields items, and `Unwind` returning more items than rows
  scanned no longer skips rows. Matches a bug fix in the reference client.
- Added a `format` parameter to `DatasetClient.CreateItemsPublicUrlAsync`, matching the reference
  client.
- Added request-body compression skip-list for already-compressed content types (images, audio,
  video, archives, office/ZIP formats, web fonts), matching the reference client's
  `isCompressibleContentType()`; a raw format under such a type (e.g. `image/bmp`) or a `+json`/`+xml`
  suffix (e.g. `image/svg+xml`) still compresses.
- `ApifyClient`'s `BaseUrl`/`PublicBaseUrl` now accept a URL that already ends with the `/v2` API
  version path without doubling it into `.../v2/v2`, matching the reference client.
- `ActorClient.StartAsync`/`ValidateInputAsync` and `RunClient.MetamorphAsync` now accept a `byte[]`
  input, sent as raw bytes instead of being JSON-encoded, matching the reference client's `ActorInput`
  (a plain object/array, or raw bytes). `TaskClient.StartAsync`'s input stays JSON-only, matching the
  reference client's `TaskStartOptions` (which has no content type to pair raw bytes with).
- **Breaking:** `ActorClient.Version`, `ActorVersionClient.EnvVar`, and every id-addressed accessor on
  `ApifyClient` (`Actor`, `Build`, `Run`, `Dataset`, `KeyValueStore`, `RequestQueue`, `Task`, `Schedule`,
  `Webhook`, `WebhookDispatch`, `Log`, `User`) now reject an empty id/name/version number instead of
  silently addressing the collection endpoint, matching the reference client's uniform `id.min(1)`
  validation.
- **Breaking:** added timeout tiers, matching the reference client's `TimeoutTier`. Every method that
  sends a request now internally picks `Short` (metadata reads/writes), `Medium` (listing/batch/trigger
  calls) or `Long` (downloads/uploads/streaming) instead of a single overall budget for every call.
  Added `ApifyClientOptions.TimeoutShortSecs` (default 5) and `TimeoutMediumSecs` (default 30);
  `TimeoutSecs` (default 360, unchanged) is now also documented as the `Long` tier's duration and the
  cap every attempt's growing timeout is clamped to regardless of tier. A method whose connection can be
  held open server-side for a `waitForFinish`-style wait (`BuildClient.GetAsync`, `RunClient.GetAsync`,
  `ActorClient.DefaultBuildAsync`/`StartAsync`, `TaskClient.StartAsync`) uses `Long` unconditionally so
  the HTTP timeout always covers the requested wait, rather than the reference's dynamic
  short-or-medium-extended-to-cover-the-wait. `RequestQueueClientOptions.TimeoutSecs` and
  `SetRecordOptions.TimeoutSecs` are unaffected: both are absolute per-call/per-client overrides that
  already took priority over any default and still do.
- Added `WithTimeout(TimeSpan)` to every resource client (every accessor on `ApifyClient`, such as `Actor()`,
  `Dataset()`, and `Actors()`), the client's general per-call(-instance) timeout override
  matching the reference client's per-call `timeoutSecs` option: every call made through that client
  instance uses the given timeout instead of its tier default. A value above
  `ApifyClientOptions.TimeoutSecs` (the overall budget) is capped at it, matching the reference client
  (raise `TimeoutSecs` itself for a longer per-call timeout); pass `TimeSpan.Zero` for no timeout at
  all, matching the reference's `'noTimeout'`. `RunClient.ChargeAsync`, `TaskClient.UpdateInputAsync`
  and `UserClient.UpdateLimitsAsync` now also honor a context timeout override (previously silently
  ignored it, since each calls the HTTP client directly rather than through a shared CRUD primitive).
- Response URL fields the OpenAPI specification marks `format: uri` (currently `ActorRun.ContainerUrl`,
  `Webhook.RequestUrl`, the client's only two typed properties among the reference client's 17
  normalized fields) are now normalized to their RFC 3986 absolute-URI form via `System.Uri`
  (lowercased/punycoded host, default port dropped, empty path becomes `/`, unsafe characters
  percent-encoded), matching the reference client's `z.url({ normalize: true })`. A present but
  invalid absolute URL now throws `FormatException` from the property getter.
- **Breaking:** `ActorVersionCollectionClient.ListAsync`/`IterateAsync` no longer take a `ListOptions`
  parameter: the endpoint returns every version in one response and never read `Offset`/`Limit`/`Desc`,
  matching the reference client.

## 0.3.5

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-09-28T115051Z` and
  the project version to `0.3.5`.
- Updated the task-publishing limit documented on `TaskClient.PublishAsync` and in `docs/tasks.md`
  from "fewer than 50 published tasks" to "not already have 10 published tasks (100 per account)",
  matching the corrected spec wording.

## 0.3.4

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-09-10T091137Z` and
  the project version to `0.3.4`. This spec update only documents `X-Apify-Pagination-*` response
  headers and the `offset`/`limit`/`desc` query parameters already supported by this client; no
  client behavior changed.
- Added missing iteration integration tests (`IterationIntegrationTests`) covering every
  `IterateAsync` collection client that previously had no dedicated test: Actors, Actor versions,
  Actor environment variables, datasets, key-value stores, request queues, tasks, schedules,
  webhooks, builds, runs, and webhook dispatches.

## 0.3.3

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-09-02T154542Z` and
  the project version to `0.3.3`.
- Added `ActorTask.Description`, matching the task's new `description` field in the OpenAPI spec.

## 0.3.2

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-08-27T071624Z` and
  the project version to `0.3.2`.

## 0.3.1

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-08-14T072928Z`.
- Corrected the publish/unpublish permission wording in `TaskClient.PublishAsync`/`UnpublishAsync`,
  `docs/tasks.md`, and the `TaskPublishUnpublish` integration test comment: publishing/unpublishing
  requires write permission to the task's Actor only, not to the task itself.
- `TaskClient.PublishAsync`'s doc comment and `docs/tasks.md` now state the concrete publish
  preconditions from the spec (Actor public, `publicConfig.inputSchemaFields` and
  `publicConfig.datasetView` set, Actor has fewer than 50 published tasks).
- Noted in `TaskPublicConfig.Categorization`'s doc comment and `docs/models.md` that the field is
  not part of the documented schema and is kept only for parity with the reference JS client.

## 0.3.0

Breaking: `RequestQueueClient` methods that previously returned a raw `JsonObject`/took an untyped
`object` now use typed models, matching the OpenAPI-documented response schemas and the typing the
sibling clients already apply to this same resource:

- `ListAndLockHeadAsync` now returns `LockedRequestQueueHead` (was `JsonObject`).
- `ProlongRequestLockAsync` now returns `RequestLockInfo` (was `JsonObject`).
- `UnlockRequestsAsync` now returns `UnlockRequestsResult` (was `JsonObject`).
- `ListRequestsAsync` now returns `RequestQueueRequestsPage` (was `JsonObject`).
- `BatchDeleteRequestsAsync` now takes `IReadOnlyList<RequestQueueRequest>` and returns
  `BatchDeleteResult` (was `object requests` / `JsonObject`).
- `RequestQueueRequest` gained `RetryCount`/`LockExpiresAt` properties, populated on requests returned
  by `ListAndLockHeadAsync`/`ListRequestsAsync`.
- `RequestQueueHead` and `LockedRequestQueueHead` gained the previously-missing `QueueModifiedAt`
  field (present in the OpenAPI spec and the reference client, but not yet exposed by this client).

## 0.2.0

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-08-05T133145Z` and the
  project version to `0.2.0`.
- Added `TaskClient.PublishAsync()` and `TaskClient.UnpublishAsync()`, plus `ActorTask.IsPublic` and
  `ActorTask.PublicConfig` (backed by the new `TaskPublicConfig` model), matching the reference
  client's task publish/unpublish support.
- Removed the duplicated AI-disclaimer paragraph from `docs/README.md` and the `ApifyClient` XML
  doc comment; it is now stated once, in the top-level `README.md`, per the client requirements.

## 0.1.4

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-07-13T092445Z` and the
  project version to `0.1.4`.

## 0.1.3

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-07-10T105921Z` and the
  project version to `0.1.3`.
- The default HTTP transport now negotiates and transparently decompresses brotli, gzip and deflate
  responses, matching the API's newly documented response compression and the reference client.

## 0.1.2

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-07-08T143931Z` and the
  project version to `0.1.2`.
- Aligned the `User-Agent` OS token with the reference client's Node `os.platform()` values (`win32`,
  `darwin`, `linux`, `android`, `freebsd`, and, for platforms without a dedicated .NET helper,
  `openbsd`, `netbsd`, `sunos`, `aix`) instead of `windows`.
- Request bodies of at least 1024 bytes are compressed before sending. The compression algorithm is
  selectable via the new `ApifyClientOptions.RequestCompression` option (`RequestCompression` enum):
  brotli (`Content-Encoding: br`) by default, or gzip (`Content-Encoding: gzip`).

## 0.1.1

- Bumped `ApifyClientVersion.ApiSpecVersion` to the Apify OpenAPI spec `v2-2026-07-07T132551Z` and the
  project version to `0.1.1`.
- Corrected a wrong `LastRunOptions` doc comment: `Origin` and `Status` are spec-declared query
  parameters on the last-run endpoints (the comment had claimed `Origin` was not); `waitForFinish` is
  intentionally omitted for parity with the reference client's `lastRun`. Behaviour unchanged.

## 0.1.0

- Initial .NET client for the Apify API (spec `v2-2026-07-02T131926Z`).
- Resource clients for Actors, Actor versions and environment variables, builds, runs, datasets,
  key-value stores, request queues, tasks, schedules, webhooks, webhook dispatches, the Apify Store,
  users, and logs.
- Async-first API (`Task`-returning, `CancellationToken`-aware) with convenience helpers consistent
  with the JS reference client: `Actor().CallAsync()`/`StartAsync()`, `ValidateInputAsync()`,
  `DefaultBuildAsync()`, `LastRun()`, run `AbortAsync`/`MetamorphAsync`/`RebootAsync`/`ResurrectAsync`/
  `ChargeAsync`/`WaitForFinishAsync`, dataset `ListItemsAsync`/`DownloadItemsAsync`/`PushItemsAsync`/
  public URLs, key-value store records and public URLs, request queue batch add with retries, and log
  streaming.
- Auto-paging lazy iteration (`IAsyncEnumerable`) across all collection clients (`IterateAsync`) and
  dataset items (`IterateItemsAsync`), plus request-queue and Store iteration, matching the reference
  client's paginated iterators.
- Run log redirection: `RunClient.GetStreamedLog(toLog, fromStart)` returns a `StreamedLog` that forwards
  a run's live log to a sink one message at a time, and `Actor`/`Task` `CallAsync` accept a `log` sink that
  redirects the run's log for the duration of the wait.
- Last-run accessors forward their `status`/`origin` filters to the run's nested dataset, key-value store,
  request queue, and log clients.
- Binary-safe storage payloads: `KeyValueStoreRecord.Value` and `DownloadItemsAsync` return `byte[]`
  (raw bytes), and `SetRecordAsync` accepts `byte[]`, so binary records and exports (e.g. XLSX) are
  not corrupted; `SetRecordJsonAsync` serializes to JSON bytes.
- `RequestQueueRequest.UserData` and `ActorEnvVar` `Name`/`Value`/`IsSecret` omit the field when set to
  `null` (rather than writing a JSON `null`), honoring the documented null-omit contract.
- `BatchAddRequestsAsync` requires a non-empty `UniqueKey` per request, splits batches by both the
  25-request count limit and the ~9 MiB payload-size limit, dispatches chunks with up to
  `BatchAddRequestsOptions.MaxParallel` concurrent calls (results merged in input order), and retries
  only the requests the API reports unprocessed in a successful response. Consistent with the reference
  client, a failed batch call reports that chunk's not-yet-processed requests as unprocessed rather
  than throwing.
- `PaginationList<T>.Count` is the number of items in the page (matching the indexer); the total across
  all pages is exposed as `Total`.
- `Datasets().GetOrCreateAsync()` and `KeyValueStores().GetOrCreateAsync()` accept an optional schema.
- `RequestQueue(id, RequestQueueClientOptions)` accepts `ClientKey` and `TimeoutSecs`;
  `PaginateRequestsAsync()` accepts `PaginateRequestsOptions` (`Limit`, `MaxPageLimit`,
  `ExclusiveStartId`, `Cursor`, `Filter`).
- Replaceable HTTP transport (`IHttpTransport`) with a default `HttpClient`-based implementation;
  automatic retries with exponential backoff and jitter, growing per-attempt timeouts, and
  HMAC-SHA256 storage URL signing.
- Public `ApifyClientVersion.ClientVersion` and `ApifyClientVersion.ApiSpecVersion` constants.
- Integration test suite, documentation with runnable examples, a data-model property reference
  (`docs/models.md`), and CI workflows for integration tests and publishing (manual NuGet.org publish
  via Trusted Publishing: the `NuGet/login` action exchanges a GitHub OIDC token for a short-lived
  key, using only the `NUGET_USER` repository secret, so no long-lived NuGet API key is stored).
