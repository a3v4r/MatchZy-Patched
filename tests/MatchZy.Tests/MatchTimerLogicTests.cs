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
}
