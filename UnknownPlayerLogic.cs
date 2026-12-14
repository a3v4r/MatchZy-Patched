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
        // belongs on spectator. keepInSpectator: a player of a team (2 or 3) who waits in spectator, because the side already
        // has players_per_team players or because a configured coach cannot coach (wingman).
        public static int AllowedTeam(int matchTeam, UnknownPlayerAction action, bool keepInSpectator = false)
        {
            if (matchTeam == 0 && action == UnknownPlayerAction.Spectator) return 1;
            if (keepInSpectator && (matchTeam == 2 || matchTeam == 3)) return 1;
            return matchTeam;
        }

        // Whether a jointeam command is let through: only to the team the player belongs on. allowSpectator: a roster player
        // (not a coach) may also go to spectator to give up their slot, e.g. a substitute who joined before a starter.
        public static bool CanJoinTeam(int matchTeam, int joiningTeam, UnknownPlayerAction action, bool keepInSpectator = false, bool allowSpectator = false)
        {
            if (allowSpectator && joiningTeam == 1 && (matchTeam == 2 || matchTeam == 3)) return true;
            return joiningTeam == AllowedTeam(matchTeam, action, keepInSpectator);
        }
    }
}
