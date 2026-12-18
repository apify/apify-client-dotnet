using System.Text.Json.Nodes;
using Apify.Client.Models;
using Xunit;

namespace Apify.Client.Tests.Unit;

/// <summary>
/// The typed accessors for fields the OpenAPI specification added to the build, run, storage, webhook, schedule,
/// and request models.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ModelAccessorTests
{
    [Fact]
    public void BuildExposesItsSourceAndExitFields()
    {
        var build = new Build(JsonNode.Parse(
            "{\"changelog\":\"Fixed\",\"exitCode\":0,\"gitBranchName\":\"main\",\"gitCommitId\":\"abc123\"}")!.AsObject());

        Assert.Equal("Fixed", build.Changelog);
        Assert.Equal(0, build.ExitCode);
        Assert.Equal("main", build.GitBranchName);
        Assert.Equal("abc123", build.GitCommitId);
    }

    [Fact]
    public void RunExposesItsConsoleUrlNormalizedAndItsStandbyConfiguration()
    {
        var run = new ActorRun(JsonNode.Parse(
            "{\"consoleUrl\":\"HTTPS://Console.Apify.com:443/view/runs/r1\",\"standby\":{\"deployment\":\"MULTI_TENANT_PAYING_USERS\"}}")!.AsObject());

        Assert.Equal("https://console.apify.com/view/runs/r1", run.ConsoleUrl);
        Assert.Equal("MULTI_TENANT_PAYING_USERS", run.Standby!["deployment"]!.GetValue<string>());
    }

    [Fact]
    public void RunWithoutStandbyHasNone()
    {
        var run = new ActorRun(new JsonObject());

        Assert.Null(run.Standby);
        Assert.Null(run.ConsoleUrl);
    }

    [Fact]
    public void StoragesExposeTheirTitle()
    {
        var data = JsonNode.Parse("{\"title\":\"My storage\"}")!.AsObject();

        Assert.Equal("My storage", new Dataset(data).Title);
        Assert.Equal("My storage", new KeyValueStore(data.DeepClone().AsObject()).Title);
        Assert.Equal("My storage", new RequestQueue(data.DeepClone().AsObject()).Title);
    }

    [Fact]
    public void WebhookExposesItsTitleAndFlags()
    {
        var webhook = new Webhook(JsonNode.Parse("{\"title\":\"Notify\",\"isEnabled\":true,\"isApifyIntegration\":false}")!.AsObject());

        Assert.Equal("Notify", webhook.Title);
        Assert.True(webhook.IsEnabled);
        Assert.False(webhook.IsApifyIntegration);
    }

    [Fact]
    public void ScheduleExposesItsTitleDescriptionAndEditorState()
    {
        var schedule = new Schedule(JsonNode.Parse("{\"title\":\"Nightly\",\"description\":\"d\",\"uiState\":{\"a\":1}}")!.AsObject());

        Assert.Equal("Nightly", schedule.Title);
        Assert.Equal("d", schedule.Description);
        Assert.Equal(1, schedule.UiState!["a"]!.GetValue<int>());
    }

    [Fact]
    public void ScheduleWithNullEditorStateHasNone()
    {
        var schedule = new Schedule(JsonNode.Parse("{\"uiState\":null}")!.AsObject());

        Assert.Null(schedule.UiState);
    }

    [Fact]
    public void RequestExposesItsLockHolderAndHandledAt()
    {
        var request = RequestQueueRequest.FromJsonObject(JsonNode.Parse(
            "{\"uniqueKey\":\"k\",\"url\":\"https://a.com\",\"lockByClient\":\"client-1\",\"handledAt\":\"2026-01-01T00:00:00.000Z\"}")!.AsObject());

        Assert.Equal("client-1", request.LockByClient);
        Assert.Equal("2026-01-01T00:00:00.000Z", request.HandledAt);
    }

    [Fact]
    public void PendingRequestWithNullHandledAtHasNoHandledAt()
    {
        var request = RequestQueueRequest.FromJsonObject(JsonNode.Parse(
            "{\"id\":\"r1\",\"uniqueKey\":\"k\",\"url\":\"https://a.com\",\"handledAt\":null}")!.AsObject());

        Assert.Null(request.HandledAt);
    }

    [Fact]
    public void ActorExposesItsServerUrlStandbySettingsAndTaggedBuilds()
    {
        var actor = new Actor(JsonNode.Parse(
            "{\"standbyUrl\":\"https://jane--echo.apify.actor\",\"actorStandby\":{\"build\":\"latest\",\"tenancy\":\"SINGLE_TENANT\"},"
            + "\"taggedBuilds\":{\"latest\":{\"buildId\":\"b1\",\"buildNumber\":\"0.0.1\"}}}")!.AsObject());

        Assert.Equal("https://jane--echo.apify.actor", actor.StandbyUrl);
        Assert.Equal("SINGLE_TENANT", actor.ActorStandby!["tenancy"]!.GetValue<string>());
        Assert.Equal("b1", actor.TaggedBuilds!["latest"]!["buildId"]!.GetValue<string>());
    }

    [Fact]
    public void ActorExposesItsStoreListingState()
    {
        var actor = new Actor(JsonNode.Parse(
            "{\"isListed\":true,\"listedAt\":\"2026-03-02T10:15:00.000Z\",\"delistedAt\":null}")!.AsObject());

        Assert.True(actor.IsListed);
        Assert.Equal("2026-03-02T10:15:00.000Z", actor.ListedAt);
        Assert.Null(actor.DelistedAt);
    }

    [Fact]
    public void ActorWithPendingListingHasNullIsListedAndKeepsListedAt()
    {
        var actor = new Actor(JsonNode.Parse(
            "{\"isListed\":null,\"listedAt\":\"2026-03-02T10:15:00.000Z\"}")!.AsObject());

        Assert.Null(actor.IsListed);
        Assert.Equal("2026-03-02T10:15:00.000Z", actor.ListedAt);
    }

    [Fact]
    public void ActorWithoutServerSettingsHasNone()
    {
        var actor = new Actor(JsonNode.Parse("{\"standbyUrl\":null}")!.AsObject());

        Assert.Null(actor.StandbyUrl);
        Assert.Null(actor.ActorStandby);
        Assert.Null(actor.TaggedBuilds);
    }

    [Fact]
    public void BuildExposesItsActorDefinition()
    {
        var build = new Build(JsonNode.Parse("{\"actorDefinition\":{\"webServerSchema\":{\"openapi\":\"3.0.0\"}}}")!.AsObject());

        Assert.Equal("3.0.0", build.ActorDefinition!["webServerSchema"]!["openapi"]!.GetValue<string>());
        Assert.Null(new Build(new JsonObject()).ActorDefinition);
    }

    [Fact]
    public void ActorVersionExposesItsActorPath()
    {
        var version = new ActorVersion(JsonNode.Parse("{\"versionNumber\":\"0.1\",\"actorPath\":\"actors/typescript-actor\"}")!.AsObject());

        Assert.Equal("actors/typescript-actor", version.ActorPath);
    }

    [Fact]
    public void ActorStoreListItemExposesTheStoreFields()
    {
        var item = new ActorStoreListItem(JsonNode.Parse(
            "{\"userFullName\":\"Jane Doe\",\"description\":\"d\",\"categories\":[\"AI_AND_ML\",\"ECOMMERCE\"],\"isVerified\":true,"
            + "\"stats\":{\"totalUsers\":6,\"actorReviewRating\":4.7,\"actorReviewCount\":69}}")!.AsObject());

        Assert.Equal("Jane Doe", item.UserFullName);
        Assert.Equal("d", item.Description);
        Assert.Equal(new[] { "AI_AND_ML", "ECOMMERCE" }, item.Categories);
        Assert.True(item.IsVerified);
        Assert.Equal(69, item.Stats!["actorReviewCount"]!.GetValue<int>());
    }

    [Fact]
    public void ActorStoreListItemWithNullOrNoCategoriesHasNone()
    {
        Assert.Null(new ActorStoreListItem(JsonNode.Parse("{\"categories\":null}")!.AsObject()).Categories);
        Assert.Null(new ActorStoreListItem(new JsonObject()).Categories);
        Assert.Null(new ActorStoreListItem(new JsonObject()).IsVerified);
    }

    [Fact]
    public void ActorVersionWithNullOrNoActorPathHasNone()
    {
        Assert.Null(new ActorVersion(JsonNode.Parse("{\"actorPath\":null}")!.AsObject()).ActorPath);
        Assert.Null(new ActorVersion(new JsonObject()).ActorPath);
    }
}
