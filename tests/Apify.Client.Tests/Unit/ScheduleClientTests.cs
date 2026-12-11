using System.Threading.Tasks;
using Xunit;

namespace Apify.Client.Tests.Unit;

/// <summary>Offline tests for <c>ScheduleClient</c>.</summary>
[Trait("Category", "Unit")]
public sealed class ScheduleClientTests
{
    private static ApifyClient Client(MockTransport transport) => new(new ApifyClientOptions
    {
        Token = "t",
        MinDelayBetweenRetriesMillis = 1,
        TimeoutSecs = 5,
        HttpTransport = transport,
    });

    [Fact]
    public async Task ScheduleGetLogReturnsTypedEntries()
    {
        var transport = new MockTransport().QueueResponse(
            200,
            "{\"data\":[{\"message\":\"Schedule invoked\",\"level\":\"INFO\",\"createdAt\":\"2019-03-26T12:28:00.370Z\"},"
            + "{\"message\":\"Cannot start\",\"level\":\"ERROR\",\"createdAt\":\"2019-03-26T12:30:00.325Z\"}]}");

        var log = await Client(transport).Schedule("s1").GetLogAsync();

        Assert.EndsWith("/schedules/s1/log", transport.LastRequest.Uri);
        Assert.Equal(2, log.Count);
        Assert.Equal("Schedule invoked", log[0].Message);
        Assert.Equal("INFO", log[0].Level);
        Assert.Equal("2019-03-26T12:28:00.370Z", log[0].CreatedAt);
        Assert.Equal("ERROR", log[1].Level);
    }

    [Fact]
    public async Task ScheduleGetLogOfFreshScheduleIsEmpty()
    {
        var transport = new MockTransport().QueueResponse(200, "{\"data\":[]}");
        Assert.Empty(await Client(transport).Schedule("s1").GetLogAsync());
    }
}
