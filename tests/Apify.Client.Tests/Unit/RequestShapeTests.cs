using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using Apify.Client.Models;
using Apify.Client.Options;
using Xunit;

namespace Apify.Client.Tests.Unit;

/// <summary>
/// Offline request-shape tests for mutating/convenience endpoints that are risky to exercise live on the
/// shared account. Each asserts the HTTP method, path, query and body the client actually sends.
/// </summary>
[Trait("Category", "Unit")]
public sealed class RequestShapeTests
{
    private static ApifyClient Client(MockTransport transport) => new(new ApifyClientOptions
    {
        Token = "t",
        MinDelayBetweenRetriesMillis = 1,
        TimeoutSecs = 5,
        HttpTransport = transport,
    });

    [Fact]
    public async Task LastRunDatasetForwardsStatusAndOrigin()
    {
        var transport = new MockTransport().QueueResponse(200, "[]");
        await Client(transport).Actor("me/act")
            .LastRun(new LastRunOptions { Status = "SUCCEEDED", Origin = "API" })
            .Dataset()
            .ListItemsAsync(new DatasetListItemsOptions());

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actors/me~act/runs/last/dataset/items", uri, StringComparison.Ordinal);
        Assert.Contains("status=SUCCEEDED", uri, StringComparison.Ordinal);
        Assert.Contains("origin=API", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LastRunKeyValueStoreForwardsStatusAndOrigin()
    {
        var transport = new MockTransport().QueueResponse(200, "value");
        await Client(transport).Actor("me/act")
            .LastRun(new LastRunOptions { Status = "SUCCEEDED", Origin = "API" })
            .KeyValueStore()
            .GetRecordAsync("OUTPUT");

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actors/me~act/runs/last/key-value-store/records/OUTPUT", uri, StringComparison.Ordinal);
        Assert.Contains("status=SUCCEEDED", uri, StringComparison.Ordinal);
        Assert.Contains("origin=API", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LastRunRequestQueueForwardsStatusAndOrigin()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.QueueHead());
        await Client(transport).Actor("me/act")
            .LastRun(new LastRunOptions { Status = "SUCCEEDED", Origin = "API" })
            .RequestQueue()
            .ListHeadAsync();

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actors/me~act/runs/last/request-queue/head", uri, StringComparison.Ordinal);
        Assert.Contains("status=SUCCEEDED", uri, StringComparison.Ordinal);
        Assert.Contains("origin=API", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LastRunLogForwardsStatusAndOrigin()
    {
        var transport = new MockTransport().QueueResponse(200, "log output");
        await Client(transport).Actor("me/act")
            .LastRun(new LastRunOptions { Status = "SUCCEEDED", Origin = "API" })
            .Log()
            .GetAsync();

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actors/me~act/runs/last/log", uri, StringComparison.Ordinal);
        Assert.Contains("status=SUCCEEDED", uri, StringComparison.Ordinal);
        Assert.Contains("origin=API", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LastRunDatasetPushItemsForwardsStatusAndOrigin()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Actor("me/act")
            .LastRun(new LastRunOptions { Status = "SUCCEEDED", Origin = "API" })
            .Dataset()
            .PushItemsAsync(new { hello = "world" });

        var request = transport.LastRequest;
        Assert.Equal("POST", request.Method);
        Assert.Contains("/actors/me~act/runs/last/dataset/items", request.Uri, StringComparison.Ordinal);
        Assert.Contains("status=SUCCEEDED", request.Uri, StringComparison.Ordinal);
        Assert.Contains("origin=API", request.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunChargeSendsBodyAndIdempotencyKey()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Run("run1").ChargeAsync(new RunChargeOptions("result", count: 3));

        var request = transport.LastRequest;
        Assert.Equal("POST", request.Method);
        Assert.Contains("/actor-runs/run1/charge", request.Uri, StringComparison.Ordinal);
        Assert.NotEqual(string.Empty, request.Header("idempotency-key"));
        var body = JsonNode.Parse(request.Body)!;
        Assert.Equal("result", body["eventName"]!.GetValue<string>());
        Assert.Equal(3, body["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task RunChargeSendsRequestIdOnlyWhenSet()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty).QueueResponse(200, string.Empty);
        var run = Client(transport).Run("run1");

        await run.ChargeAsync(new RunChargeOptions("e") { RequestId = "req-1" });
        Assert.Equal("req-1", JsonNode.Parse(transport.LastRequest.Body)!["requestId"]!.GetValue<string>());

        await run.ChargeAsync(new RunChargeOptions("e"));
        Assert.Null(JsonNode.Parse(transport.LastRequest.Body)!.AsObject()["requestId"]);
    }

    [Fact]
    public async Task RunChargeUsesProvidedIdempotencyKey()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Run("run1").ChargeAsync(new RunChargeOptions("e", idempotencyKey: "fixed-key"));
        Assert.Equal("fixed-key", transport.LastRequest.Header("idempotency-key"));
    }

    [Fact]
    public async Task MetamorphSendsTargetActorIdAndInput()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        await Client(transport).Run("run1").MetamorphAsync("apify/other", new { x = 1 }, new MetamorphOptions { Build = "latest" });

        var request = transport.LastRequest;
        Assert.Equal("POST", request.Method);
        Assert.Contains("/actor-runs/run1/metamorph", request.Uri, StringComparison.Ordinal);
        Assert.Contains("targetActorId=apify%2Fother", request.Uri, StringComparison.Ordinal);
        Assert.Contains("build=latest", request.Uri, StringComparison.Ordinal);
        Assert.Equal(1, JsonNode.Parse(request.Body)!["x"]!.GetValue<int>());
    }

    [Fact]
    public async Task ResurrectSendsOptions()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        await Client(transport).Run("run1").ResurrectAsync(new RunResurrectOptions { Build = "beta", MemoryMbytes = 1024 });

        var uri = transport.LastRequest.Uri;
        Assert.Contains("/actor-runs/run1/resurrect", uri, StringComparison.Ordinal);
        Assert.Contains("build=beta", uri, StringComparison.Ordinal);
        Assert.Contains("memory=1024", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RebootPostsToRebootPath()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        await Client(transport).Run("run1").RebootAsync();

        var request = transport.LastRequest;
        Assert.Equal("POST", request.Method);
        Assert.Contains("/actor-runs/run1/reboot", request.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AbortSendsGracefullyFlag()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        await Client(transport).Run("run1").AbortAsync(true);
        Assert.Contains("gracefully=1", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DefaultBuildFetchesBuildsDefault()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Build("build1"));
        await Client(transport).Actor("me~a").DefaultBuildAsync(10);

        var request = transport.LastRequest;
        Assert.Equal("GET", request.Method);
        Assert.Contains("/actors/me~a/builds/default", request.Uri, StringComparison.Ordinal);
        Assert.Contains("waitForFinish=10", request.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestQueueOptionsApplyClientKey()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.QueueHead());
        await Client(transport).RequestQueue("q1", new RequestQueueClientOptions { ClientKey = "ck-123" }).ListHeadAsync(5);

        Assert.Contains("clientKey=ck-123", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestQueueOptionsApplyTimeout()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.QueueHead());
        await Client(transport).RequestQueue("q1", new RequestQueueClientOptions { TimeoutSecs = 2.0 }).ListHeadAsync(5);

        // The per-queue timeout must be threaded down to the transport (first attempt uses it directly).
        Assert.Equal(2.0, transport.Timeouts[0]);
    }

    [Fact]
    public async Task WithTimeoutOverridesTheTierDefaultForEveryCallOnThatClient()
    {
        // WithTimeout overrides the tier default, as the reference client's per-call `timeoutSecs`, up to the overall budget
        // (ApifyClientOptions.TimeoutSecs, see the cap test below).
        var transport = new MockTransport()
            .QueueResponse(200, SpecFixtures.Actor("x"))
            .QueueResponse(200, SpecFixtures.Actor("x"));
        var client = new ApifyClient(new ApifyClientOptions
        {
            Token = "t",
            MinDelayBetweenRetriesMillis = 1,
            TimeoutSecs = 100, // overall budget, comfortably above the override below
            HttpTransport = transport,
        });
        var actor = client.Actor("x").WithTimeout(TimeSpan.FromSeconds(20));

        await actor.GetAsync();
        await actor.UpdateAsync(new { title = "t" });

        // ActorClient.GetAsync/UpdateAsync are both Short-tier (5s default) absent the override.
        Assert.Equal(20.0, transport.Timeouts[0]);
        Assert.Equal(20.0, transport.Timeouts[1]);
    }

    [Fact]
    public async Task WithTimeoutAboveTheOverallBudgetIsCappedAtIt()
    {
        // As in the reference client, a timeout above timeoutMaxSecs (ApifyClientOptions.TimeoutSecs) is capped at it.
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Actor("x"));
        var client = new ApifyClient(new ApifyClientOptions
        {
            Token = "t",
            MinDelayBetweenRetriesMillis = 1,
            TimeoutSecs = 100, // overall budget
            HttpTransport = transport,
        });

        await client.Actor("x").WithTimeout(TimeSpan.FromSeconds(500)).GetAsync();

        Assert.Equal(100.0, transport.Timeouts[0]);
    }

    [Fact]
    public async Task WithTimeoutZeroMeansNoTimeout()
    {
        // TimeSpan.Zero means no timeout, as the reference client's 'noTimeout': it bypasses the overall-budget cap.
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Actor("x"));

        await Client(transport).Actor("x").WithTimeout(TimeSpan.Zero).GetAsync();

        Assert.Equal(0.0, transport.Timeouts[0]);
    }

    [Theory]
    [InlineData("run")]
    [InlineData("task")]
    [InlineData("user")]
    public async Task WithTimeoutIsHonoredByMethodsCallingHttpClientCoreDirectly(string which)
    {
        // Regression test: RunClient.ChargeAsync, TaskClient.UpdateInputAsync, and UserClient.UpdateLimitsAsync call
        // HttpClientCore directly and used to ignore the context's timeout override.
        var transport = new MockTransport().QueueResponse(200, "{\"data\":{}}");
        var client = new ApifyClient(new ApifyClientOptions
        {
            Token = "t",
            MinDelayBetweenRetriesMillis = 1,
            TimeoutSecs = 100, // overall budget, comfortably above the override below
            HttpTransport = transport,
        });

        switch (which)
        {
            case "run":
                await client.Run("run1").WithTimeout(TimeSpan.FromSeconds(42)).ChargeAsync(new RunChargeOptions("eventA"));
                break;
            case "task":
                await client.Task("task1").WithTimeout(TimeSpan.FromSeconds(42)).UpdateInputAsync(new { foo = "bar" });
                break;
            case "user":
                await client.Me().WithTimeout(TimeSpan.FromSeconds(42)).UpdateLimitsAsync(new { maxMonthlyUsageUsd = 1 });
                break;
        }

        Assert.Equal(42.0, transport.Timeouts[0]);
    }

    [Fact]
    public async Task UpdateLimitsPutsToMeLimits()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Me().UpdateLimitsAsync(new { maxMonthlyUsageUsd = 100 });

        var request = transport.LastRequest;
        Assert.Equal("PUT", request.Method);
        Assert.Contains("/users/me/limits", request.Uri, StringComparison.Ordinal);
        Assert.Equal(100, JsonNode.Parse(request.Body)!["maxMonthlyUsageUsd"]!.GetValue<int>());
    }

    [Fact]
    public async Task PublishPutsIsPublicTrue()
    {
        var transport = new MockTransport().QueueResponse(
            200,
            SpecFixtures.Task("t1", "\"isPublic\":true,\"publicConfig\":{\"publishedAt\":\"2026-01-01T00:00:00.000Z\",\"seoTitle\":\"My task\"}"));
        var task = await Client(transport).Task("t1").PublishAsync();

        var request = transport.LastRequest;
        Assert.Equal("PUT", request.Method);
        Assert.Contains("/actor-tasks/t1", request.Uri, StringComparison.Ordinal);
        Assert.True(JsonNode.Parse(request.Body)!["isPublic"]!.GetValue<bool>());
        Assert.True(task.IsPublic);
        Assert.Equal("2026-01-01T00:00:00.000Z", task.PublicConfig!.PublishedAt);
        Assert.Equal("My task", task.PublicConfig!.SeoTitle);
    }

    [Fact]
    public async Task UnpublishPutsIsPublicFalse()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Task("t1", "\"isPublic\":false"));
        var task = await Client(transport).Task("t1").UnpublishAsync();

        var request = transport.LastRequest;
        Assert.Equal("PUT", request.Method);
        Assert.Contains("/actor-tasks/t1", request.Uri, StringComparison.Ordinal);
        Assert.False(JsonNode.Parse(request.Body)!["isPublic"]!.GetValue<bool>());
        Assert.False(task.IsPublic);
    }

    [Fact]
    public async Task DatasetListItemsJoinsMultiValueParamsAsCsv()
    {
        // fields/omit/unwind are list parameters: each is joined with a comma (URL-encoded as %2C).
        var transport = new MockTransport().QueueResponse(200, "[]");
        await Client(transport).Dataset("ds1").ListItemsAsync(new DatasetListItemsOptions
        {
            Fields = new[] { "name", "url" },
            Omit = new[] { "secret" },
            Unwind = new[] { "results" },
        });

        var uri = transport.LastRequest.Uri;
        Assert.Contains("fields=name%2Curl", uri, StringComparison.Ordinal);
        Assert.Contains("omit=secret", uri, StringComparison.Ordinal);
        Assert.Contains("unwind=results", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunListJoinsStatusAsCsv()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(0));
        await Client(transport).Runs().ListAsync(null, new RunListOptions { Status = new[] { "SUCCEEDED", "RUNNING" } });

        Assert.Contains("status=SUCCEEDED%2CRUNNING", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListRequestsJoinsFilterAsCsv()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.QueueHead());
        await Client(transport).RequestQueue("q1").ListRequestsAsync(new ListRequestsOptions
        {
            Filter = new[] { ListRequestsOptions.FilterLocked, ListRequestsOptions.FilterPending },
        });

        Assert.Contains("filter=locked%2Cpending", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MaxTotalChargeUsdIsFormattedWithInvariantCulture()
    {
        // Under a culture that uses a comma decimal separator, the double must still be sent with a '.'.
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
            await Client(transport).Actor("act").StartAsync(null, new ActorStartOptions { MaxTotalChargeUsd = 12.5 });

            var uri = transport.LastRequest.Uri;
            Assert.Contains("maxTotalChargeUsd=12.5", uri, StringComparison.Ordinal);
            Assert.DoesNotContain("12%2C5", uri, StringComparison.Ordinal); // would appear if the comma culture leaked in
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task StartAsyncSendsRawBytesInputVerbatimWithoutJsonEncoding()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        var rawInput = new byte[] { 0x00, 0x01, 0xFF, (byte)'{', (byte)'}' };

        await Client(transport).Actor("act").StartAsync(rawInput, new ActorStartOptions { ContentType = "application/octet-stream" });

        Assert.Equal(rawInput, transport.LastRequest.BodyBytes);
        Assert.Equal("application/octet-stream", transport.LastRequest.Header("Content-Type"));
    }

    [Fact]
    public async Task MetamorphAsyncSendsRawBytesInputVerbatimWithoutJsonEncoding()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Run("r"));
        var rawInput = new byte[] { 0x10, 0x20, 0x30 };

        await Client(transport).Run("run1").MetamorphAsync(
            "other-actor",
            rawInput,
            new MetamorphOptions { ContentType = "application/octet-stream" });

        Assert.Equal(rawInput, transport.LastRequest.BodyBytes);
    }

    [Fact]
    public async Task LargeRequestBodyIsBrotliCompressed()
    {
        // A JSON body at or above the 1 KiB threshold is sent brotli-compressed: the transport sees the
        // "br" Content-Encoding, and brotli-decompressing the raw bytes recovers the original JSON.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var bigValue = new string('x', 4096);
        await Client(transport).Dataset("ds1").PushItemsAsync(new { blob = bigValue });

        var request = transport.LastRequest;
        Assert.Equal("br", request.Header("Content-Encoding"));

        using var input = new System.IO.MemoryStream(request.BodyBytes);
        using var brotli = new System.IO.Compression.BrotliStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new System.IO.MemoryStream();
        await brotli.CopyToAsync(output);
        var decoded = System.Text.Encoding.UTF8.GetString(output.ToArray());
        Assert.Equal(bigValue, JsonNode.Parse(decoded)!["blob"]!.GetValue<string>());
    }

    [Fact]
    public async Task LargeRequestBodyIsGzipCompressedWhenGzipSelected()
    {
        // With RequestCompression.Gzip, a body of at least 1 KiB is sent with the "gzip" Content-Encoding, and decompressing it
        // recovers the JSON.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var client = new ApifyClient(new ApifyClientOptions
        {
            Token = "t",
            MinDelayBetweenRetriesMillis = 1,
            TimeoutSecs = 5,
            HttpTransport = transport,
            RequestCompression = RequestCompression.Gzip,
        });
        var bigValue = new string('x', 4096);
        await client.Dataset("ds1").PushItemsAsync(new { blob = bigValue });

        var request = transport.LastRequest;
        Assert.Equal("gzip", request.Header("Content-Encoding"));

        using var input = new System.IO.MemoryStream(request.BodyBytes);
        using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new System.IO.MemoryStream();
        await gzip.CopyToAsync(output);
        var decoded = System.Text.Encoding.UTF8.GetString(output.ToArray());
        Assert.Equal(bigValue, JsonNode.Parse(decoded)!["blob"]!.GetValue<string>());
    }

    [Fact]
    public async Task LargeRequestBodyUsesBrotliByDefault()
    {
        // The default RequestCompression is brotli, so a large body is brotli-compressed even without any
        // explicit option, keeping the brotli path the reference-preferred default.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Dataset("ds1").PushItemsAsync(new { blob = new string('y', 4096) });

        Assert.Equal("br", transport.LastRequest.Header("Content-Encoding"));
    }

    [Fact]
    public async Task LargeAlreadyCompressedContentTypeIsSentUncompressed()
    {
        // image/png carries its own compression, so the body is not compressed: no Content-Encoding, and the bytes are unchanged.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var bigPng = new byte[4096];
        Array.Fill(bigPng, (byte)0xAB);

        await Client(transport).KeyValueStore("kvs1").SetRecordAsync("k", bigPng, "image/png");

        var request = transport.LastRequest;
        Assert.Equal(string.Empty, request.Header("Content-Encoding"));
        Assert.Equal(bigPng, request.BodyBytes);
    }

    [Fact]
    public async Task LargeRawFormatUnderAnAlreadyCompressedPrefixIsStillCompressed()
    {
        // image/bmp sits under the "image/" prefix but is itself uncompressed, so it is still compressed
        // like any other large body (the already-compressed skip-list excludes it explicitly).
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var bigBmp = new byte[4096];
        Array.Fill(bigBmp, (byte)0xCD);

        await Client(transport).KeyValueStore("kvs1").SetRecordAsync("k", bigBmp, "image/bmp");

        Assert.Equal("br", transport.LastRequest.Header("Content-Encoding"));
    }

    [Fact]
    public async Task LargeStructuredSyntaxSuffixUnderAnAlreadyCompressedPrefixIsStillCompressed()
    {
        // image/svg+xml sits under the "image/" prefix but the +xml structured-syntax suffix marks it as
        // text, so it is still compressed.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var bigSvg = System.Text.Encoding.UTF8.GetBytes("<svg>" + new string('x', 4096) + "</svg>");

        await Client(transport).KeyValueStore("kvs1").SetRecordAsync("k", bigSvg, "image/svg+xml");

        Assert.Equal("br", transport.LastRequest.Header("Content-Encoding"));
    }

    [Fact]
    public async Task LargeOctetStreamIsStillCompressed()
    {
        // application/octet-stream is deliberately off the already-compressed list: it is the catch-all for
        // unknown binary data and SetRecordJsonAsync's content type, so it is still compressed.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var bigBlob = new byte[4096];
        Array.Fill(bigBlob, (byte)0x42);

        await Client(transport).KeyValueStore("kvs1").SetRecordAsync("k", bigBlob, "application/octet-stream");

        Assert.Equal("br", transport.LastRequest.Header("Content-Encoding"));
    }

    [Theory]
    // The threshold (MinCompressBytes = 1024) is inclusive: exactly 1024 bytes is compressed, 1023 is not.
    // A raw byte payload gives exact control over the body size (no JSON framing to account for).
    [InlineData(1024, "br")]
    [InlineData(1023, "")]
    public async Task CompressionThresholdIsInclusiveAt1024Bytes(int size, string expectedEncoding)
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        var payload = new byte[size]; // zero-filled: size is exact and it compresses when over the threshold
        await Client(transport).KeyValueStore("s1").SetRecordAsync("OUTPUT", payload, "application/octet-stream");

        Assert.Equal(expectedEncoding, transport.LastRequest.Header("Content-Encoding"));
    }

    [Fact]
    public async Task SmallRequestBodyIsNotCompressed()
    {
        // A body below the 1 KiB threshold is sent verbatim with no Content-Encoding header.
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).Dataset("ds1").PushItemsAsync(new { blob = "small" });

        var request = transport.LastRequest;
        Assert.Equal(string.Empty, request.Header("Content-Encoding"));
        Assert.Equal("small", JsonNode.Parse(request.Body)!["blob"]!.GetValue<string>());
    }

    [Fact]
    public async Task SetRecordSendsRawBytesWithVerbatimContentType()
    {
        // A binary write must send the bytes verbatim (incl. 0xFF) as ByteArrayContent and set the
        // content type exactly as given, without appending "; charset=...".
        var bytes = new byte[] { 0x00, 0xFF, 0x10, 0x7F };
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).KeyValueStore("s1").SetRecordAsync("OUTPUT", bytes, "application/octet-stream");

        var request = transport.LastRequest;
        Assert.Equal("PUT", request.Method);
        Assert.Contains("/key-value-stores/s1/records/OUTPUT", request.Uri, StringComparison.Ordinal);
        Assert.Equal("application/octet-stream", request.Header("Content-Type"));
        Assert.DoesNotContain("charset", request.Header("Content-Type"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(bytes, request.BodyBytes);
    }

    [Fact]
    public async Task ListHeadDecodesRequestQueueHead()
    {
        var transport = new MockTransport().QueueResponse(200, """
            {"data":{"limit":3,"queueModifiedAt":"2018-03-14T23:00:00.000Z","hadMultipleClients":false,
            "items":[{"id":"r1","uniqueKey":"k1","url":"https://example.com"}]}}
            """);
        var head = await Client(transport).RequestQueue("q1").ListHeadAsync(3);

        Assert.Equal(3, head.Limit);
        Assert.Equal("2018-03-14T23:00:00.000Z", head.QueueModifiedAt);
        Assert.False(head.HadMultipleClients);
        Assert.Equal("r1", Assert.Single(head.Items).Id);
    }

    [Fact]
    public async Task ListAndLockHeadDecodesLockedRequestQueueHead()
    {
        var transport = new MockTransport().QueueResponse(200, """
            {"data":{"limit":2,"queueModifiedAt":"2018-03-14T23:00:00.000Z","hadMultipleClients":true,
            "lockSecs":60,"queueHasLockedRequests":true,"clientKey":"client-one",
            "items":[{"id":"r1","uniqueKey":"k1","url":"https://example.com","method":"GET",
            "retryCount":0,"lockExpiresAt":"2022-06-14T23:00:00.000Z"}]}}
            """);
        var head = await Client(transport).RequestQueue("q1").ListAndLockHeadAsync(60, 2);

        var request = transport.LastRequest;
        Assert.Equal("POST", request.Method);
        Assert.Contains("/request-queues/q1/head/lock", request.Uri, StringComparison.Ordinal);
        Assert.Contains("lockSecs=60", request.Uri, StringComparison.Ordinal);
        Assert.Equal(2, head.Limit);
        Assert.Equal("2018-03-14T23:00:00.000Z", head.QueueModifiedAt);
        Assert.Equal(60, head.LockSecs);
        Assert.True(head.HadMultipleClients);
        Assert.True(head.QueueHasLockedRequests);
        Assert.Equal("client-one", head.ClientKey);
        var item = Assert.Single(head.Items);
        Assert.Equal("r1", item.Id);
        Assert.Equal("k1", item.UniqueKey);
        Assert.Equal(0, item.RetryCount);
        Assert.Equal("2022-06-14T23:00:00.000Z", item.LockExpiresAt);
    }

    [Fact]
    public async Task ProlongRequestLockDecodesLockExpiresAt()
    {
        var transport = new MockTransport().QueueResponse(200, "{\"data\":{\"lockExpiresAt\":\"2022-06-14T23:00:00.000Z\"}}");
        var info = await Client(transport).RequestQueue("q1").ProlongRequestLockAsync("r1", 30);

        var request = transport.LastRequest;
        Assert.Equal("PUT", request.Method);
        Assert.Contains("/request-queues/q1/requests/r1/lock", request.Uri, StringComparison.Ordinal);
        Assert.Contains("lockSecs=30", request.Uri, StringComparison.Ordinal);
        Assert.Equal("2022-06-14T23:00:00.000Z", info.LockExpiresAt);
    }

    [Fact]
    public async Task UnlockRequestsDecodesUnlockedCount()
    {
        var transport = new MockTransport().QueueResponse(200, "{\"data\":{\"unlockedCount\":3}}");
        var result = await Client(transport).RequestQueue("q1").UnlockRequestsAsync();

        Assert.Equal("POST", transport.LastRequest.Method);
        Assert.Contains("/request-queues/q1/requests/unlock", transport.LastRequest.Uri, StringComparison.Ordinal);
        Assert.Equal(3, result.UnlockedCount);
    }

    [Fact]
    public async Task ListRequestsDecodesCursorPage()
    {
        var transport = new MockTransport().QueueResponse(200, """
            {"data":{"limit":2,"cursor":"c0","nextCursor":"c1",
            "items":[{"id":"r1","uniqueKey":"k1","url":"https://example.com"}]}}
            """);
        var page = await Client(transport).RequestQueue("q1").ListRequestsAsync();

        Assert.Equal(2, page.Limit);
        Assert.Equal("c0", page.Cursor);
        Assert.Equal("c1", page.NextCursor);
        Assert.Equal("r1", Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task BatchDeleteRequestsSendsIdentifiersAndDecodesResult()
    {
        var transport = new MockTransport().QueueResponse(200, """
            {"data":{"processedRequests":[{"id":"r1","uniqueKey":"k1"}],
            "unprocessedRequests":[{"uniqueKey":"k2","url":"https://example.com/2"}]}}
            """);
        var result = await Client(transport).RequestQueue("q1").BatchDeleteRequestsAsync(new[]
        {
            new RequestQueueRequest { Id = "r1" },
            new RequestQueueRequest { UniqueKey = "k2" },
        });

        var request = transport.LastRequest;
        Assert.Equal("DELETE", request.Method);
        Assert.Contains("/request-queues/q1/requests/batch", request.Uri, StringComparison.Ordinal);
        var sent = JsonNode.Parse(request.Body)!.AsArray();
        Assert.Equal("r1", sent[0]!["id"]!.GetValue<string>());
        Assert.Equal("k2", sent[1]!["uniqueKey"]!.GetValue<string>());

        Assert.Equal("r1", Assert.Single(result.ProcessedRequests).Id);
        Assert.Equal("k2", Assert.Single(result.UnprocessedRequests).UniqueKey);
    }

    [Fact]
    public async Task SetRecordWithContentEncodingSendsItVerbatimAndSkipsClientCompression()
    {
        // A body the caller already gzipped must not be compressed again: the header stays "gzip" and the bytes are valid single-pass gzip.
        var plaintext = Encoding.UTF8.GetBytes(new string('x', 2048));
        var preCompressed = Gzip(plaintext);

        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).KeyValueStore("s1").SetRecordAsync(
            "report.json",
            preCompressed,
            "application/json",
            new SetRecordOptions { ContentEncoding = "gzip" });

        var request = transport.LastRequest;
        Assert.Equal("gzip", request.Header("Content-Encoding"));
        // Sent as-is (not re-compressed): the raw bytes on the wire are exactly the pre-compressed input.
        Assert.Equal(preCompressed, request.BodyBytes);
    }

    [Fact]
    public async Task SetRecordWithContentEncodingIsTrimmed()
    {
        var transport = new MockTransport().QueueResponse(200, string.Empty);
        await Client(transport).KeyValueStore("s1").SetRecordAsync(
            "k",
            new byte[] { 1, 2, 3 },
            "application/octet-stream",
            new SetRecordOptions { ContentEncoding = "  identity  " });

        Assert.Equal("identity", transport.LastRequest.Header("Content-Encoding"));
    }

    [Fact]
    public async Task SetRecordWithWhitespaceOnlyContentEncodingThrowsWithoutSendingRequest()
    {
        var transport = new MockTransport();
        await Assert.ThrowsAsync<ArgumentException>(() => Client(transport).KeyValueStore("s1").SetRecordAsync(
            "k",
            new byte[] { 1, 2, 3 },
            "application/octet-stream",
            new SetRecordOptions { ContentEncoding = "   " }));
        Assert.Equal(0, transport.CallCount);
    }

    private static byte[] Gzip(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionMode.Compress))
        {
            gzip.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    [Fact]
    public async Task GetRequestAcceptsAPendingRequestWithANullHandledAt()
    {
        // A pending stored request carries only the required fields and handledAt: null; the response
        // validation must accept it and the model must expose no handled time.
        var transport = new MockTransport().QueueResponse(200, "{\"data\":{\"id\":\"r1\",\"uniqueKey\":\"k\",\"url\":\"https://a.com\",\"handledAt\":null}}");

        var request = await Client(transport).RequestQueue("q1").GetRequestAsync("r1");

        Assert.NotNull(request);
        Assert.Equal("r1", request.Id);
        Assert.Null(request.HandledAt);
    }

    [Fact]
    public async Task UserByIdServesLimitsAndMonthlyUsage()
    {
        var transport = new MockTransport()
            .QueueResponse(200, SpecFixtures.AccountLimits())
            .QueueResponse(200, SpecFixtures.MonthlyUsage())
            .QueueResponse(200, string.Empty);
        var user = Client(transport).User("abc");

        await user.LimitsAsync();
        Assert.Equal("GET", transport.LastRequest.Method);
        Assert.EndsWith("/users/abc/limits", transport.LastRequest.Uri, StringComparison.Ordinal);

        await user.MonthlyUsageAsync("2026-06-01");
        Assert.Contains("/users/abc/usage/monthly?date=2026-06-01", transport.LastRequest.Uri, StringComparison.Ordinal);

        await user.UpdateLimitsAsync(new { maxMonthlyUsageUsd = 5 });
        Assert.Equal("PUT", transport.LastRequest.Method);
        Assert.EndsWith("/users/abc/limits", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunListSendsTheDeploymentFilterAsACommaSeparatedList()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(0));

        await Client(transport).Runs().ListAsync(
            new ListOptions(),
            new RunListOptions { Status = new[] { "READY", "RUNNING" }, Deployment = new[] { "SINGLE_TENANT", "MULTI_TENANT_OWNER_PAID" } });

        Assert.Contains("deployment=SINGLE_TENANT%2CMULTI_TENANT_OWNER_PAID", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoreListSendsIncludeInputSchema()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(0));

        await Client(transport).Store().ListAsync(new StoreListOptions { IncludeInputSchema = true });

        Assert.Contains("includeInputSchema=1", transport.LastRequest.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoreListAndIterationNeverSendSortBy()
    {
        // The API ignores sortBy on the Store, so the client has no option for it and sends none.
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(0)).QueueResponse(200, SpecFixtures.Page(0));
        var options = new StoreListOptions { Limit = 5, Category = "AI_AND_ML", Username = "apify", PricingModel = "FREE" };

        await Client(transport).Store().ListAsync(options);
        await foreach (var unused in Client(transport).Store().IterateAsync(options))
        {
        }

        Assert.Equal(2, transport.CallCount);
        Assert.All(transport.Received, request => Assert.DoesNotContain("sortBy", request.Uri, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task StoreSearchSendsTheQueryTheLimitAndTheFiltersButNoOffset()
    {
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(0));

        await Client(transport).Store().SearchAsync(new StoreSearchOptions
        {
            Search = "web scraper",
            Limit = 10,
            Category = "AI_AND_ML",
            Username = "apify",
            PricingModel = "FREE",
            IncludeUnrunnableActors = true,
            IncludeInputSchema = true,
        });

        var uri = transport.LastRequest.Uri;
        Assert.Equal(1, transport.CallCount);
        Assert.Contains("search=web scraper", Uri.UnescapeDataString(uri).Replace("+", " ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("limit=10", uri, StringComparison.Ordinal);
        Assert.Contains("category=AI_AND_ML", uri, StringComparison.Ordinal);
        Assert.Contains("username=apify", uri, StringComparison.Ordinal);
        Assert.Contains("pricingModel=FREE", uri, StringComparison.Ordinal);
        Assert.Contains("includeUnrunnableActors=1", uri, StringComparison.Ordinal);
        Assert.Contains("includeInputSchema=1", uri, StringComparison.Ordinal);
        Assert.DoesNotContain("offset", uri, StringComparison.Ordinal);
        Assert.DoesNotContain("sortBy", uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoreSearchReturnsTheItemsAndTheLimitOnly()
    {
        // A search fills total and count with the number of returned Actors, which is why the result does not expose them.
        var transport = new MockTransport().QueueResponse(200, SpecFixtures.Page(2, SpecFixtures.StoreItem("a"), SpecFixtures.StoreItem("b")));

        var result = await Client(transport).Store().SearchAsync(new StoreSearchOptions { Search = "scraper" });

        Assert.Equal(new[] { "a", "b" }, new[] { result.Items[0].Id, result.Items[1].Id });
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1000, result.Limit);
        Assert.Equal(1, transport.CallCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task StoreSearchRejectsAMissingQueryBeforeAnyRequest(string? search)
    {
        var transport = new MockTransport();

        await Assert.ThrowsAnyAsync<ArgumentException>(() => Client(transport).Store().SearchAsync(new StoreSearchOptions { Search = search }));

        Assert.Equal(0, transport.CallCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task StoreSearchRejectsANonPositiveLimitBeforeAnyRequest(int limit)
    {
        var transport = new MockTransport();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Client(transport).Store().SearchAsync(new StoreSearchOptions { Search = "scraper", Limit = limit }));

        Assert.Equal(0, transport.CallCount);
    }
}
