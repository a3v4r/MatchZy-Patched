namespace MatchZy
{
    // When map_result and series_end are sent again. No CounterStrikeSharp here, so that it can be unit tested (see tests/).
    public static class EventRetryLogic
    {
        public static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(5);

        // attempt: how many have failed; null = give up
        public static TimeSpan? NextDelay(int attempt, TimeSpan elapsed)
        {
            TimeSpan delay = TimeSpan.FromSeconds(attempt switch { 1 => 2, 2 => 5, _ => 10 });
            return elapsed + delay > GiveUpAfter ? null : delay;
        }

        // A refused event (e.g. a wrong token) will be refused again.
        public static bool IsTemporary(int statusCode) => statusCode is 408 or 429 or >= 500;
    }
}
