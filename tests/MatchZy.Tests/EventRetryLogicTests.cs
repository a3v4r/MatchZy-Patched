using MatchZy;

namespace MatchZy.Tests;

public class EventRetryLogicTests
{
    [Fact]
    public void WaitsLongerAfterTheFirstAttempts()
    {
        Assert.Equal(TimeSpan.FromSeconds(2), EventRetryLogic.NextDelay(1, TimeSpan.Zero));
        Assert.Equal(TimeSpan.FromSeconds(5), EventRetryLogic.NextDelay(2, TimeSpan.FromSeconds(2)));
        Assert.Equal(TimeSpan.FromSeconds(10), EventRetryLogic.NextDelay(3, TimeSpan.FromSeconds(7)));
        Assert.Equal(TimeSpan.FromSeconds(10), EventRetryLogic.NextDelay(20, TimeSpan.FromSeconds(180)));
    }

    [Fact]
    public void GivesUpAfterFiveMinutes() => Assert.Null(EventRetryLogic.NextDelay(30, TimeSpan.FromSeconds(295)));

    [Theory]
    [InlineData(500, true)]
    [InlineData(503, true)]
    [InlineData(429, true)]
    [InlineData(401, false)]
    [InlineData(404, false)]
    public void RetriesOnlyTemporaryErrors(int statusCode, bool expected) => Assert.Equal(expected, EventRetryLogic.IsTemporary(statusCode));
}
