using MatchZy;

namespace MatchZy.Tests;

public class MatchTimerLogicTests
{
    private static readonly MatchTimerToken Scheduled = new(Generation: 3, MatchId: 42, MapNumber: 1);

    [Fact]
    public void SameMatchAndMapIsCurrent() => Assert.True(MatchTimerLogic.IsStillCurrent(Scheduled, new(3, 42, 1)));

    [Fact]
    public void ResetOrNewMatchWithSameIdIsNotCurrent() => Assert.False(MatchTimerLogic.IsStillCurrent(Scheduled, new(4, 42, 1)));

    [Fact]
    public void OtherMatchIsNotCurrent() => Assert.False(MatchTimerLogic.IsStillCurrent(Scheduled, new(3, 43, 1)));

    [Fact]
    public void OtherMapIsNotCurrent() => Assert.False(MatchTimerLogic.IsStillCurrent(Scheduled, new(3, 42, 0)));

    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MapChangeIsPendingUntilTheMapStarts()
    {
        Assert.True(MatchTimerLogic.IsMapChangePending(Scheduled, Scheduled, Now.AddSeconds(10), Now));
        Assert.False(MatchTimerLogic.IsMapChangePending(null, Scheduled, Now.AddSeconds(10), Now));
    }

    [Fact]
    public void MapChangeOfAStoppedMatchIsNotPending() =>
        Assert.False(MatchTimerLogic.IsMapChangePending(Scheduled, new(4, -1, 0), Now.AddSeconds(10), Now));

    [Fact]
    public void MapChangeThatNeverCameDoesNotBlockTheMatch() =>
        Assert.False(MatchTimerLogic.IsMapChangePending(Scheduled, Scheduled, Now, Now.AddSeconds(1)));
}
