using MatchZy;

namespace MatchZy.Tests;

public class UnknownPlayerLogicTests
{
    private const int None = 0, Spectator = 1, Terrorist = 2, CounterTerrorist = 3;

    [Theory]
    [InlineData("kick")]
    [InlineData("KICK")]
    [InlineData(" kick ")]
    [InlineData("\"kick\"")]
    public void KickOnlyForKick(string value) => Assert.Equal(UnknownPlayerAction.Kick, UnknownPlayerLogic.Parse(value));

    [Theory]
    [InlineData("spectator")]
    [InlineData("Spectator")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("kik")]
    [InlineData("1")]
    public void AnythingElseKeepsSpectator(string? value) => Assert.Equal(UnknownPlayerAction.Spectator, UnknownPlayerLogic.Parse(value));

    [Fact]
    public void UnknownPlayerMayOnlyJoinSpectator()
    {
        Assert.True(UnknownPlayerLogic.CanJoinTeam(None, Spectator, UnknownPlayerAction.Spectator));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, CounterTerrorist, UnknownPlayerAction.Spectator));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, Terrorist, UnknownPlayerAction.Spectator));
        // Auto-select would put the player on a team.
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, None, UnknownPlayerAction.Spectator));
    }

    [Fact]
    public void KickModeKeepsOriginalJoinTeamCheck()
    {
        // As in the original: only the player's own match team (none for an unknown player, who is kicked anyway).
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, Spectator, UnknownPlayerAction.Kick));
        Assert.True(UnknownPlayerLogic.CanJoinTeam(None, None, UnknownPlayerAction.Kick));
        Assert.Equal(None, UnknownPlayerLogic.AllowedTeam(None, UnknownPlayerAction.Kick));
    }

    [Theory]
    [InlineData(UnknownPlayerAction.Spectator)]
    [InlineData(UnknownPlayerAction.Kick)]
    public void RosterPlayersJoinOnlyTheirTeam(UnknownPlayerAction action)
    {
        // After matchzy_addplayer the player's match team is a side, so a spectator may join it.
        Assert.True(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, CounterTerrorist, action));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, Terrorist, action));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, Spectator, action));
        Assert.True(UnknownPlayerLogic.CanJoinTeam(Spectator, Spectator, action));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(Spectator, Terrorist, action));
    }

    [Theory]
    [InlineData(UnknownPlayerAction.Spectator)]
    [InlineData(UnknownPlayerAction.Kick)]
    public void PlayerKeptInSpectatorMayOnlyJoinSpectator(UnknownPlayerAction action)
    {
        // The side already has players_per_team players: a substitute waits in spectator.
        Assert.Equal(Spectator, UnknownPlayerLogic.AllowedTeam(CounterTerrorist, action, keepInSpectator: true));
        Assert.True(UnknownPlayerLogic.CanJoinTeam(Terrorist, Spectator, action, keepInSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(Terrorist, Terrorist, action, keepInSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(Terrorist, CounterTerrorist, action, keepInSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(Terrorist, None, action, keepInSpectator: true));
    }

    [Theory]
    [InlineData(UnknownPlayerAction.Spectator)]
    [InlineData(UnknownPlayerAction.Kick)]
    public void RosterPlayerMayGiveUpSlotWhenAllowed(UnknownPlayerAction action)
    {
        // A substitute who joined before a starter goes to spectator to free the slot.
        Assert.True(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, Spectator, action, allowSpectator: true));
        Assert.True(UnknownPlayerLogic.CanJoinTeam(Terrorist, Spectator, action, keepInSpectator: true, allowSpectator: true));
        // The own side as before, never the other side or auto-select.
        Assert.True(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, CounterTerrorist, action, allowSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, Terrorist, action, allowSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(CounterTerrorist, None, action, allowSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(Terrorist, Terrorist, action, keepInSpectator: true, allowSpectator: true));
    }

    [Fact]
    public void AllowSpectatorDoesNotLetUnknownPlayersJoinSides()
    {
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, CounterTerrorist, UnknownPlayerAction.Spectator, allowSpectator: true));
        Assert.False(UnknownPlayerLogic.CanJoinTeam(None, Spectator, UnknownPlayerAction.Kick, allowSpectator: true));
    }

    [Fact]
    public void KeepInSpectatorOnlyAffectsTeamPlayers()
    {
        Assert.Equal(Spectator, UnknownPlayerLogic.AllowedTeam(Spectator, UnknownPlayerAction.Spectator, keepInSpectator: true));
        Assert.Equal(Spectator, UnknownPlayerLogic.AllowedTeam(None, UnknownPlayerAction.Spectator, keepInSpectator: true));
        Assert.Equal(None, UnknownPlayerLogic.AllowedTeam(None, UnknownPlayerAction.Kick, keepInSpectator: true));
    }

    [Fact]
    public void DefaultConfigKeepsUnknownPlayersAsSpectators()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "MatchZy.csproj"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        string line = File.ReadAllLines(Path.Combine(dir!, "cfg", "MatchZy", "config.cfg"))
            .Single(l => l.StartsWith(UnknownPlayerLogic.CvarName + " "));
        Assert.Equal(UnknownPlayerAction.Spectator, UnknownPlayerLogic.Parse(line[UnknownPlayerLogic.CvarName.Length..]));
    }
}
