# Storages

The three storage types (datasets, key-value stores, and request queues) share the same collection
shape: `ListAsync(StorageListOptions? options = null)` (one page),
`IterateAsync(StorageListOptions? options = null)` → `IAsyncEnumerable<T>` (lazy, all pages), and
`GetOrCreateAsync(string? name = null)` (dataset and key-value store collections additionally accept an
optional `JsonNode? schema = null` to register a storage schema on creation). Storages can also be
reached from a run (`client.Run(id).Dataset()`, `.KeyValueStore()`, `.RequestQueue()`).

> Snippets run in an `async` context with `ImplicitUsings` disabled, so every `using`, `System` included, is listed.

`StorageListOptions` fields:

| Field | Type | Description |
|---|---|---|
| `Offset` | `int?` | Number of storages to skip from the start. |
| `Limit` | `int?` | Maximum number of storages to return in the page. |
| `Desc` | `bool?` | Sort newest-first when `true`. |
| `Unnamed` | `bool?` | Include unnamed storages when `true` (they are excluded by default). |
| `Ownership` | `string?` | Filter by ownership (e.g. only storages owned by the current account). |
| `ChunkSize` | `int?` | Page size used by `IterateAsync` (positive; the smaller of this and the remaining `Limit` is requested per call). Never sent to the API. |

## Datasets

`client.Datasets()` / `client.Dataset(id)`.

- `GetAsync()` → `Dataset?`; `UpdateAsync(object newFields)` → `Dataset`; `DeleteAsync()`.
- `ListItemsAsync(DatasetListItemsOptions? options = null)` → `PaginationList<JsonNode?>` (one page; pagination via
  response headers). The page's `Count` is the larger of the dataset rows the API scanned and the items returned,
  so `Clean`/`SkipEmpty` can leave it above `Items.Count`; to page by hand, request the next page at
  `Offset + Math.Min(Count, Limit)`, and use `Items.Count` for the number of items.
- `IterateItemsAsync(DatasetListItemsOptions? options = null)` → `IAsyncEnumerable<JsonNode?>`: lazily iterate every
  item across pages, fetching each page on demand.
- `DownloadItemsAsync(DownloadItemsFormat format, DatasetDownloadOptions? options = null)` → serialized items as
  `byte[]` (raw bytes, so binary formats like `Xlsx` are not corrupted; decode text formats yourself).
- `StreamItemsAsync(DownloadItemsFormat format, DatasetDownloadOptions? options = null)` → the same export as a
  `Stream`, so a large export is processed incrementally instead of buffered into memory. Unlike
  `DownloadItemsAsync`, this is a single attempt (not retried); dispose the stream when done, which also
  releases the underlying connection.
- `PushItemsAsync(object items)`: push one object or an array of objects (or a string holding their JSON
  serialization). Anything else, such as a bare number or an array of non-objects, throws `ArgumentException`
  before a request is sent, because the API accepts only objects.
- `GetStatisticsAsync()` → `JsonObject` (throws if the dataset does not exist).
- `CreateItemsPublicUrlAsync(DatasetListItemsOptions? options = null, int? expiresInSecs = null, DownloadItemsFormat? format = null)` → `string` (a signed public URL; it grants read access to the whole dataset until it expires, and the options only set the default shape of the response, which anyone holding the URL can change; `format` defaults to `Json`; `expiresInSecs` must be positive, leave it out for a URL that never expires, otherwise `ArgumentOutOfRangeException` is thrown before any request).

`DatasetListItemsOptions` selects and reshapes items: `Offset`/`Limit` (pagination: `Limit` is the number of
dataset rows read, in total across pages when iterating; `0` or unset means no cap), `ChunkSize` (the page
size `IterateItemsAsync` requests, never sent to the API; without it and `Limit`, iteration loads the whole
dataset in one response), `Desc` (reverse
order), `Fields`/`OutputFields`/`Omit` (choose columns), `Unwind`/`Flatten` (restructure nested
fields), `Clean`/`SkipEmpty`/`SkipHidden`/`SkipFailedPages` (drop unwanted rows), `Simplified`,
`View`, and `Signature` (for signed public URLs).

`DownloadItemsAsync`'s `format` argument is the `DownloadItemsFormat` enum, whose values map to the
API's export formats:

| Value | Format |
|---|---|
| `Json` | JSON array. |
| `Jsonl` | Newline-delimited JSON. |
| `Csv` | Comma-separated values. |
| `Xlsx` | Microsoft Excel (XLSX) workbook (binary). |
| `Xml` | XML. |
| `Rss` | RSS feed. |
| `Html` | HTML table. |

`DatasetDownloadOptions` adds format-specific export options on top of the item filtering/projection:

| Field | Type | Description |
|---|---|---|
| `Items` | `DatasetListItemsOptions?` | The shared item filtering/projection options to apply before export. |
| `Attachment` | `bool?` | Set `Content-Disposition: attachment` on the response. |
| `Bom` | `bool?` | Prepend a UTF-8 BOM (useful for Excel-compatible CSV). |
| `Delimiter` | `string?` | The CSV field delimiter (default `,`). |
| `SkipHeaderRow` | `bool?` | Omit the CSV header row. |
| `XmlRoot` | `string?` | Name of the root XML element (default `items`). |
| `XmlRow` | `string?` | Name of the per-item XML element (default `item`). |
| `FeedTitle` | `string?` | Title used for RSS/Atom feed exports. |
| `FeedDescription` | `string?` | Description used for RSS/Atom feed exports. |

```csharp
using System;
using System.IO;
using System.Text;
using Apify.Client;
using Apify.Client.Options;

var client = new ApifyClient("my-api-token");
var dataset = await client.Datasets().GetOrCreateAsync("my-dataset");
await client.Dataset(dataset.Id!).PushItemsAsync(new[] { new { url = "https://a.com", n = 1 } });
var page = await client.Dataset(dataset.Id!).ListItemsAsync(new DatasetListItemsOptions { Limit = 100 });
Console.WriteLine(page.Items.Count); // items in this page; page.Total is the count across all pages
var csvBytes = await client.Dataset(dataset.Id!).DownloadItemsAsync(DownloadItemsFormat.Csv);
Console.WriteLine(Encoding.UTF8.GetString(csvBytes)); // CSV is text; decode the raw bytes

// Stream a large export to a file instead of buffering it all in memory.
await using var csvStream = await client.Dataset(dataset.Id!).StreamItemsAsync(DownloadItemsFormat.Csv);
await using var file = File.Create("items.csv");
await csvStream.CopyToAsync(file);
```

## Key-value stores

`client.KeyValueStores()` / `client.KeyValueStore(id)`.

- `GetAsync()` → `KeyValueStore?`; `UpdateAsync(object newFields)` → `KeyValueStore`; `DeleteAsync()`.
- `ListKeysAsync(ListKeysOptions? options = null)` → `KeyValueStoreKeysPage` (one page).
- `IterateKeysAsync(IterateKeysOptions? options = null)` → `IAsyncEnumerable<KeyValueStoreKey>`: lazily
  iterate every key across pages, fetching each page (sized by `ChunkSize`) on demand.
- `RecordExistsAsync(string key)` → `bool`.
- `GetRecordAsync(string key, GetRecordOptions? options = null)` → `KeyValueStoreRecord?`.
  `KeyValueStoreRecord.Value` is a `byte[]` of the record's raw bytes (so binary records survive intact);
  decode it according to `KeyValueStoreRecord.ContentType`, for example `Encoding.UTF8.GetString(record.Value)`
  for text, or `JsonSerializer.Deserialize<T>(record.Value)` for JSON.
- `SetRecordAsync(string key, byte[] value, string contentType, SetRecordOptions? options = null)` and
  `SetRecordJsonAsync(string key, object? value)` (serializes `value` to JSON bytes).
- `DeleteRecordAsync(string key)`.
- `GetRecordPublicUrlAsync(string key)` → `string` and
  `CreateKeysPublicUrlAsync(ListKeysOptions? options = null, int? expiresInSecs = null)` → `string` (both signed public URLs; the keys URL grants read access to the full key list until it expires, and its options only set the default shape of the response, which anyone holding the URL can change; `expiresInSecs` must be positive, leave it out for a URL that never expires, otherwise `ArgumentOutOfRangeException` is thrown before any request).

`ListKeysOptions` fields: `Limit` (page size), `ExclusiveStartKey` (start after this key),
`Prefix` (only keys with this prefix), `Collection` (a named record collection), and `Signature`
(for signed public URLs). `IterateKeysOptions` fields: `Limit` (total across all pages),
`ChunkSize` (page size, defaults to 1000; client-side only, never sent to the API; `MaxPageLimit` is its
older name, and `ChunkSize` wins if both are set), `ExclusiveStartKey`, `Collection`, and `Prefix`. `GetRecordOptions` fields: `Attachment` (request a
download disposition) and `Signature`. `SetRecordOptions` fields: `TimeoutSecs`, `DoNotRetryTimeouts`,
and `ContentEncoding` (upload a value that is already compressed; see below).

```csharp
using System;
using System.Text;
using System.Text.Json;
using Apify.Client;

var client = new ApifyClient("my-api-token");
var store = await client.KeyValueStores().GetOrCreateAsync("my-store");

// Write JSON, then read it back and decode the raw bytes.
await client.KeyValueStore(store.Id!).SetRecordJsonAsync("OUTPUT", new { answer = 42 });
var record = await client.KeyValueStore(store.Id!).GetRecordAsync("OUTPUT");
if (record is not null)
{
    Console.WriteLine("content type: " + record.ContentType);
    Console.WriteLine("as text: " + Encoding.UTF8.GetString(record.Value));
    var output = JsonSerializer.Deserialize<JsonElement>(record.Value);
    Console.WriteLine("answer: " + output.GetProperty("answer").GetInt32());
}

// Write raw bytes directly (binary-safe).
await client.KeyValueStore(store.Id!).SetRecordAsync("blob", new byte[] { 0x00, 0xFF }, "application/octet-stream");
```

### Uploading a pre-compressed record

`SetRecordOptions.ContentEncoding` uploads a value you already compressed yourself (`gzip`, `br`,
`zstd`, `deflate`, or `identity`), sent verbatim as the `Content-Encoding` header: the client sends the bytes
as-is and skips its own compression, so they are never compressed twice.

```csharp
using System.IO;
using System.IO.Compression;
using Apify.Client;
using Apify.Client.Options;

var client = new ApifyClient("my-api-token");
var store = await client.KeyValueStores().GetOrCreateAsync("my-store");

byte[] Gzip(byte[] data)
{
    using var output = new MemoryStream();
    using (var gzip = new GZipStream(output, CompressionMode.Compress))
    {
        gzip.Write(data, 0, data.Length);
    }

    return output.ToArray();
}

var gzippedReport = Gzip(System.Text.Encoding.UTF8.GetBytes("{\"rows\":1000000}"));
await client.KeyValueStore(store.Id!).SetRecordAsync(
    "report.json",
    gzippedReport,
    "application/json",
    new SetRecordOptions { ContentEncoding = "gzip" });
```

## Request queues

`client.RequestQueues()` / `client.RequestQueue(id, RequestQueueClientOptions? options = null)`. The
options set a stable `ClientKey` (required to manage locks the client created) and a per-queue
`TimeoutSecs`.

- `GetAsync()` → `RequestQueue?`; `UpdateAsync(object newFields)` → `RequestQueue`; `DeleteAsync()`.
- `AddRequestAsync(RequestQueueRequest request, bool forefront = false)` → `RequestQueueOperationInfo`.
- `GetRequestAsync(string id)` → `RequestQueueRequest?` (null if not found);
  `UpdateRequestAsync(RequestQueueRequest request, bool forefront = false)` → `RequestQueueOperationInfo`;
  `DeleteRequestAsync(string id)` (no return value).
- `ListHeadAsync(int? limit = null)` → `RequestQueueHead`;
  `ListAndLockHeadAsync(int lockSecs, int? limit = null)` → `LockedRequestQueueHead` (each item's
  `RequestQueueRequest.LockExpiresAt`/`RetryCount` is populated).
- `BatchAddRequestsAsync(IReadOnlyList<RequestQueueRequest> requests, bool forefront = false, BatchAddRequestsOptions? options = null)`
  → `BatchAddResult`: auto-chunks by count (25) and payload size (~9 MiB) and retries unprocessed
  requests. Every request needs a non-empty `UniqueKey`.
- `BatchDeleteRequestsAsync(IReadOnlyList<RequestQueueRequest> requests)` → `BatchDeleteResult`: delete a
  batch of requests in one call; each entry identifies the request to delete via `Id` and/or `UniqueKey`.
- `ListRequestsAsync(ListRequestsOptions? options = null)` → `RequestQueueRequestsPage` and
  `PaginateRequestsAsync(PaginateRequestsOptions? options = null)` → `IAsyncEnumerable<RequestQueueRequest>`.
- Lock management: `ProlongRequestLockAsync(string id, int lockSecs, bool forefront = false)` →
  `RequestLockInfo`, `DeleteRequestLockAsync(string id, bool forefront = false)`,
  `UnlockRequestsAsync()` → `UnlockRequestsResult`.
- `WithClientKey(string clientKey)` → `RequestQueueClient`: returns a copy of this client bound to the
  given client key (a fluent alternative to passing `RequestQueueClientOptions.ClientKey` on
  `client.RequestQueue(id, options)`); the client key ties lock ownership to this client.

`BatchAddRequestsOptions` fields: `MaxUnprocessedRequestsRetries` (retry attempts for requests the API
leaves unprocessed), `MaxParallel` (how many chunks are sent concurrently), and
`MinDelayBetweenUnprocessedRequestsRetriesMillis` (backoff before retrying unprocessed requests).
`ListRequestsOptions`/`PaginateRequestsOptions` fields: `Limit`, `ExclusiveStartId`, `Cursor`, and
`Filter` (an `IReadOnlyList<string>?` of one or more of `"pending"`/`"locked"`, so several states can be
requested at once); `PaginateRequestsOptions` also has `ChunkSize` (page size, defaults to 1000; `MaxPageLimit` is its older name).

```csharp
using System;
using System.Collections.Generic;
using Apify.Client;
using Apify.Client.Models;

var client = new ApifyClient("my-api-token");
var queue = await client.RequestQueues().GetOrCreateAsync("my-queue");
var rq = client.RequestQueue(queue.Id!);

await rq.AddRequestAsync(new RequestQueueRequest("https://example.com", "example"));

var batch = new List<RequestQueueRequest>();
for (var i = 0; i < 100; i++)
{
    batch.Add(new RequestQueueRequest($"https://example.com/{i}", $"key-{i}"));
}
var result = await rq.BatchAddRequestsAsync(batch);
Console.WriteLine(result.ProcessedRequests.Count);

await foreach (var request in rq.PaginateRequestsAsync())
{
    Console.WriteLine(request.Url);
}
```
