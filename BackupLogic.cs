namespace MatchZy
{
    // Helpers for round backups. This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public static class BackupLogic
    {
        // A Valve round backup (mp_backup_round_file) is a KeyValues file: complete when it has content, its braces balance
        // (ignoring braces inside quoted strings, e.g. player names) and it ends with the closing brace. The file is written at
        // round start, so a copy taken at the same moment can be cut off half way.
        public static bool IsCompleteValveBackup(string? content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            int depth = 0;
            bool opened = false;
            bool inQuotes = false;
            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];
                if (inQuotes)
                {
                    if (c == '\\') i++; // Escaped character inside a string.
                    else if (c == '"') inQuotes = false;
                    continue;
                }
                if (c == '"') inQuotes = true;
                else if (c == '{') { depth++; opened = true; }
                else if (c == '}')
                {
                    depth--;
                    if (depth < 0) return false;
                }
            }
            return opened && depth == 0 && !inQuotes && content.TrimEnd().EndsWith('}');
        }

        // Get5 (RestoreFromBackup): pause counts stored in a backup are only used when the backup is for another match or map, or
        // the match is not live (e.g. after a server restart). Restoring a round of the live map keeps the current counts, so
        // a team does not get its pauses back.
        public static bool IsForDifferentMatch(bool isLive, long currentMatchId, int currentMapNumber, string currentMap,
            string? backupMatchId, string? backupMapNumber, string? backupMap)
        {
            return !isLive
                || backupMapNumber != currentMapNumber.ToString()
                || !string.Equals(backupMap, currentMap, StringComparison.OrdinalIgnoreCase)
                || backupMatchId != currentMatchId.ToString();
        }

        // A count stored in a backup; missing or invalid values (e.g. backups from older versions) are 0.
        public static int ParseCount(string? value)
        {
            return int.TryParse(value, out int count) && count > 0 ? count : 0;
        }

        // A loaded match restored on a server in the other game mode (e.g. a wingman match after a restart with +game_mode 1)
        // has to reload the map in the match's mode, as LoadMatchFromJSON does; the live cfg is picked by game_mode.
        // Not for a pug (no match loaded), whose default config is never wingman.
        public static bool IsGameModeReloadRequired(bool matchLoaded, bool wingman, int gameMode, int gameType)
        {
            return matchLoaded && (gameMode != (wingman ? 2 : 1) || gameType != 0);
        }

        // The map to load before the round is restored, or null to restore on the current map.
        public static string? GetRestoreMapToLoad(string? backupMap, string currentMap, bool gameModeReloadRequired)
        {
            if (backupMap != null && backupMap != currentMap) return backupMap;
            return gameModeReloadRequired ? backupMap ?? currentMap : null;
        }

        // A restore queued while a started match was in CS2 warmup can only run from HandleMatchStart, which a started match
        // never reaches again, so once the warmup ends (e.g. mp_warmup_end) it is stale. Not live (loadbackup after a server
        // restart) the queue waits for the ready-up and must stay.
        public static bool ShouldDropQueuedRestoreOnWarmupEnd(bool isMatchLive, bool matchStarted, bool isRestorePending)
        {
            return isMatchLive && matchStarted && isRestorePending;
        }

        // "backup_type" of a between-maps backup. Round backups have no "backup_type".
        public const string PreliveBackupType = "prelive";

        // Written when a map of a series ends and the series goes on. mapNumber is the map about to be played, the same 0-based
        // index as in round backup names (matchzy_<matchid>_<mapnumber>_roundNN.json).
        public static string PreliveFileName(long matchId, int mapNumber)
        {
            return $"matchzy_{matchId}_{mapNumber}_prelive.json";
        }

        public static bool IsPreliveBackup(IReadOnlyDictionary<string, string> backupData)
        {
            return backupData.TryGetValue("backup_type", out var type) && type == PreliveBackupType;
        }

        // Why a between-maps backup cannot be loaded (for the log), or null. mapNumber is the backup's match config
        // CurrentMapNumber, fileMapNumber its "mapnumber".
        public static string? GetPreliveError(string? matchId, int mapNumber, int maplistCount, IReadOnlyList<string> mapSides, string? fileMapNumber)
        {
            if (!long.TryParse(matchId, out _)) return "no match id";
            if (mapNumber < 0 || mapNumber >= maplistCount) return $"map number {mapNumber} is not in the map list ({maplistCount} maps)";
            if (mapNumber >= mapSides.Count) return $"no map side for map number {mapNumber}";
            // SetMapSides leaves the knife flag and sides as they were for any other value.
            if (mapSides[mapNumber] is not ("knife" or "team1_ct" or "team1_t" or "team2_ct" or "team2_t")) return $"unknown map side \"{mapSides[mapNumber]}\" for map number {mapNumber}";
            if (fileMapNumber != null && fileMapNumber != mapNumber.ToString()) return $"mapnumber {fileMapNumber} does not match the match config ({mapNumber})";
            return null;
        }

        // A between-maps backup replaces the running match, so in a started match (knife, side selection, live) it is only
        // loaded when the same file is given twice in a row. True: refuse this time and remember the file.
        public static bool PreliveNeedsConfirm(bool matchStarted, string confirmFileName, string fileName)
        {
            return matchStarted && confirmFileName != fileName;
        }

        // matchzy_listbackups line of a between-maps backup: "<file> <timestamp> <team1> <team2> <map> prelive <series1> <series2>".
        // Round backup lines end with the map score instead and have _roundNN in the file name.
        public static string PreliveListLine(string file, IReadOnlyDictionary<string, string> backupData)
        {
            string Get(string key) => backupData.TryGetValue(key, out var value) ? value : "";
            return $"{file} {Get("timestamp")} {Get("team1_name")} {Get("team2_name")} {Get("map_name")} prelive {Get("team1_series_score")} {Get("team2_series_score")}";
        }
    }
}
