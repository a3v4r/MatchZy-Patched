namespace MatchZy
{
    // What happens to a player who joins a match with rosters but is not in them (nor in its spectators).
    public enum UnknownPlayerAction
    {
        // Moved to spectator and kept there; matchzy_addplayer can then put the player on a team.
        Spectator,
        // Kicked, as in the original MatchZy.
        Kick,
    }

    // Pure logic for matchzy_unknown_player_action. This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public static class UnknownPlayerLogic
    {
        public const string CvarName = "matchzy_unknown_player_action";

        // Only "kick" kicks: anything else (also an empty or misspelled value) keeps the player as a spectator.
        public static UnknownPlayerAction Parse(string? value)
        {
            return string.Equals(value?.Trim().Trim('"').Trim(), "kick", StringComparison.OrdinalIgnoreCase)
                ? UnknownPlayerAction.Kick
                : UnknownPlayerAction.Spectator;
        }

        // Team numbers as in CS2: 0 none, 1 spectator, 2 terrorist, 3 counter-terrorist.
        // matchTeam: the player's team in the loaded match (0 when the player is not in it). An unknown player kept on the server
        // belongs on spectator.
        public static int AllowedTeam(int matchTeam, UnknownPlayerAction action)
        {
            return matchTeam == 0 && action == UnknownPlayerAction.Spectator ? 1 : matchTeam;
        }

        // Whether a jointeam command is let through: only to the team the player belongs on.
        public static bool CanJoinTeam(int matchTeam, int joiningTeam, UnknownPlayerAction action)
        {
            return joiningTeam == AllowedTeam(matchTeam, action);
        }
    }
}
