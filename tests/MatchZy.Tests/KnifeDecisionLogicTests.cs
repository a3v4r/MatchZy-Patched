using MatchZy;

namespace MatchZy.Tests;

public class KnifeDecisionLogicTests
{
    [Theory]
    [InlineData("stay", 3, KnifeDecision.Stay)]
    [InlineData("stay", 2, KnifeDecision.Stay)]
    [InlineData("switch", 3, KnifeDecision.Switch)]
    [InlineData("swap", 2, KnifeDecision.Switch)]
    [InlineData(" STAY ", 3, KnifeDecision.Stay)]
    // ct / t: the side the knife winner gets
    [InlineData("ct", 3, KnifeDecision.Stay)]
    [InlineData("ct", 2, KnifeDecision.Switch)]
    [InlineData("t", 2, KnifeDecision.Stay)]
    [InlineData("T", 3, KnifeDecision.Switch)]
    // stay / switch do not need to know the winner
    [InlineData("switch", 0, KnifeDecision.Switch)]
    public void Parse(string argument, int knifeWinnerSide, KnifeDecision expected) =>
        Assert.Equal(expected, KnifeDecisionLogic.Parse(argument, knifeWinnerSide));

    [Theory]
    [InlineData("", 3)]
    [InlineData("team1", 3)]
    [InlineData("terrorist", 2)]
    [InlineData("ct", 0)] // unknown knife winner
    [InlineData("t", 1)]
    public void ParseRejects(string argument, int knifeWinnerSide) =>
        Assert.Null(KnifeDecisionLogic.Parse(argument, knifeWinnerSide));

    [Theory]
    [InlineData(0, 100, null)] // 0 = no limit
    [InlineData(-5, 1, null)]
    [InlineData(60, 1, 59)]
    [InlineData(60, 59, 1)]
    [InlineData(60, 60, 0)]
    [InlineData(60, 75, 0)]
    public void TimeLeft(int timeLimit, int secondsUsed, int? expected) =>
        Assert.Equal(expected, KnifeDecisionLogic.TimeLeft(timeLimit, secondsUsed));
}
