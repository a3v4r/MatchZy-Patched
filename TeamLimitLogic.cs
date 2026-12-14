namespace MatchZy
{
    // A player on the server as the team size limit sees it. Team numbers as in CS2: 0 none, 1 spectator, 2 T, 3 CT.
    // IsTeammate: in the rosters ("players") of the same match team as the player being placed.
    public readonly record struct SidePlayer(int Team, bool IsBot, bool IsCoach, bool IsTeammate);

    // Pure logic for players_per_team in a match with rosters. This file must not depend on CounterStrikeSharp so that it can
    // be unit tested (see tests/).
    public static class TeamLimitLogic
    {
        // Players who take a slot on a side: humans of the same match team. Coaches do not.
        public static int CountPlayersOnSide(IEnumerable<SidePlayer> others, int side)
        {
            return others.Count(p => p.Team == side && !p.IsBot && !p.IsCoach && p.IsTeammate);
        }

        // playersPerTeam <= 0 means no limit.
        public static bool IsSideFull(int playersOnSide, int playersPerTeam)
        {
            return playersPerTeam > 0 && playersOnSide >= playersPerTeam;
        }

        // Placing many roster players at once (match load, veto start), when nobody has moved yet: per match team (1 or 2),
        // players already on their side keep their slot first, in order, then the others in order. Returns, per index,
        // whether the player gets a slot (the others wait in spectator).
        public static bool[] AssignSlots(IReadOnlyList<(int MatchTeam, bool OnSide)> players, int playersPerTeam)
        {
            bool[] hasSlot = new bool[players.Count];
            Dictionary<int, int> taken = new();
            foreach (bool onSidePass in new[] { true, false })
            {
                for (int i = 0; i < players.Count; i++)
                {
                    if (players[i].OnSide != onSidePass) continue;
                    taken.TryGetValue(players[i].MatchTeam, out int count);
                    if (IsSideFull(count, playersPerTeam)) continue;
                    taken[players[i].MatchTeam] = count + 1;
                    hasSlot[i] = true;
                }
            }
            return hasSlot;
        }
    }
}
