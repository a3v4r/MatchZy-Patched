using MatchZy;

namespace MatchZy.Tests;

public class TeamLimitLogicTests
{
    private const int Spectator = 1, Terrorist = 2, CounterTerrorist = 3;

    private static SidePlayer Teammate(int team) => new(team, IsBot: false, IsCoach: false, IsTeammate: true);

    [Fact]
    public void CountsOnlyTeammatesOnTheSide()
    {
        var others = new List<SidePlayer>
        {
            Teammate(CounterTerrorist),
            Teammate(CounterTerrorist),
            Teammate(Spectator),
            Teammate(Terrorist),
            new(CounterTerrorist, IsBot: false, IsCoach: true, IsTeammate: true),
            new(CounterTerrorist, IsBot: true, IsCoach: false, IsTeammate: false),
            // The other team's player, e.g. while the sides are being swapped.
            new(CounterTerrorist, IsBot: false, IsCoach: false, IsTeammate: false),
        };
        Assert.Equal(2, TeamLimitLogic.CountPlayersOnSide(others, CounterTerrorist));
        Assert.Equal(1, TeamLimitLogic.CountPlayersOnSide(others, Terrorist));
    }

    [Theory]
    [InlineData(4, 5, false)]
    [InlineData(5, 5, true)]
    [InlineData(6, 5, true)]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, true)]
    [InlineData(10, 0, false)]
    [InlineData(10, -1, false)]
    public void SideIsFullAtPlayersPerTeam(int onSide, int playersPerTeam, bool expected)
    {
        Assert.Equal(expected, TeamLimitLogic.IsSideFull(onSide, playersPerTeam));
    }

    [Fact]
    public void SixthPlayerWaitsWithFiveTeammatesOnSide()
    {
        var others = Enumerable.Range(0, 5).Select(_ => Teammate(CounterTerrorist)).ToList();
        Assert.True(TeamLimitLogic.IsSideFull(TeamLimitLogic.CountPlayersOnSide(others, CounterTerrorist), 5));
        // A coach on the side does not take a slot.
        others[0] = others[0] with { IsCoach = true };
        Assert.False(TeamLimitLogic.IsSideFull(TeamLimitLogic.CountPlayersOnSide(others, CounterTerrorist), 5));
    }

    [Fact]
    public void PlayersAlreadyOnSideKeepTheirSlots()
    {
        // Team 1: a substitute in spectator listed first, then five players on their side.
        var players = new List<(int, bool)> { (1, false), (1, true), (1, true), (1, true), (1, true), (1, true) };
        Assert.Equal(new[] { false, true, true, true, true, true }, TeamLimitLogic.AssignSlots(players, 5));
    }

    [Fact]
    public void SlotsAreCountedPerTeam()
    {
        var players = new List<(int, bool)> { (1, false), (2, false), (1, false), (2, false), (1, false) };
        Assert.Equal(new[] { true, true, true, true, false }, TeamLimitLogic.AssignSlots(players, 2));
    }

    [Fact]
    public void NoLimitGivesEveryoneASlot()
    {
        var players = new List<(int, bool)> { (1, true), (1, true), (1, false) };
        Assert.All(TeamLimitLogic.AssignSlots(players, 0), Assert.True);
    }
}
