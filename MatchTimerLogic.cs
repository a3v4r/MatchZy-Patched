namespace MatchZy
{
    // The match a delayed action (map change, reset) was scheduled for. Generation is raised whenever the match is reset or a
    // new one is loaded, so a timer left from a stopped match does not act on the next one.
    // This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public readonly record struct MatchTimerToken(int Generation, long MatchId, int MapNumber);

    public static class MatchTimerLogic
    {
        public static bool IsStillCurrent(MatchTimerToken scheduled, MatchTimerToken current) => scheduled == current;

        // The change is dropped with its match. It also stops blocking the ready-up once the map should long have started
        // (e.g. a workshop map that does not load), so that the match can still be started.
        public static bool IsMapChangePending(MatchTimerToken? scheduledFor, MatchTimerToken current, DateTime until, DateTime now) =>
            scheduledFor.HasValue && IsStillCurrent(scheduledFor.Value, current) && now < until;
    }
}
