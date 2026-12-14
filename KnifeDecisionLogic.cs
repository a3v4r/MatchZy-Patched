namespace MatchZy
{
    public enum KnifeDecision
    {
        Stay,
        Switch,
    }

    // The side decision after the knife round made by an admin (matchzy_side_decision), and its time limit
    // (matchzy_side_selection_timeout, Get5's get5_time_to_make_knife_decision).
    // This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public static class KnifeDecisionLogic
    {
        // "stay", "switch" / "swap", or the side the knife winner gets: "ct" / "t". knifeWinnerSide: 2 = T, 3 = CT.
        // null for anything else (also "ct" / "t" when the knife winner is unknown).
        public static KnifeDecision? Parse(string argument, int knifeWinnerSide)
        {
            switch (argument.Trim().ToLowerInvariant())
            {
                case "stay":
                    return KnifeDecision.Stay;
                case "switch":
                case "swap":
                    return KnifeDecision.Switch;
                case "ct":
                    return SideDecision(3, knifeWinnerSide);
                case "t":
                    return SideDecision(2, knifeWinnerSide);
                default:
                    return null;
            }
        }

        private static KnifeDecision? SideDecision(int wantedSide, int knifeWinnerSide)
        {
            if (knifeWinnerSide != 2 && knifeWinnerSide != 3) return null;
            return wantedSide == knifeWinnerSide ? KnifeDecision.Stay : KnifeDecision.Switch;
        }

        // Seconds the knife winner has left to choose, or null when there is no time limit (timeLimit 0).
        public static int? TimeLeft(int timeLimit, int secondsUsed)
        {
            if (timeLimit <= 0) return null;
            return Math.Max(0, timeLimit - secondsUsed);
        }
    }
}
