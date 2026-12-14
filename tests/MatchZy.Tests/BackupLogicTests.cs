using MatchZy;

namespace MatchZy.Tests;

public class BackupLogicTests
{
    private const string Complete = "\"SaveFile\"\n{\n\t\"round\"\t\"5\"\n\t\"FirstHalfScore\"\n\t{\n\t\t\"team1\"\t\"3\"\n\t}\n}\n";

    [Fact]
    public void CompleteFile() => Assert.True(BackupLogic.IsCompleteValveBackup(Complete));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("\"SaveFile\"\n{\n\t\"round\"\t\"5\"\n\t\"FirstHalfScore\"\n\t{\n\t\t\"team1\"")] // cut off half way
    [InlineData("\"SaveFile\"\n{\n\t\"round\"\t\"5\"\n")]                                        // closing brace missing
    [InlineData("\"SaveFile\"\n{\n\t\"name\"\t\"unterminated")]                                  // cut inside a string
    [InlineData("\"SaveFile\"")]                                                                  // no body
    [InlineData("}{")]
    public void IncompleteFile(string? content) => Assert.False(BackupLogic.IsCompleteValveBackup(content));

    [Fact]
    public void BracesInsideNamesAreIgnored()
    {
        Assert.True(BackupLogic.IsCompleteValveBackup("\"SaveFile\"\n{\n\t\"name\"\t\"{{Pro}} \\\"x\\\" {\"\n}\n"));
    }

    [Theory]
    [InlineData(true, "14", "0", "de_nuke", false)]   // a round of the live map: keep the current pause counts
    [InlineData(false, "14", "0", "de_nuke", true)]   // not live (e.g. server restarted)
    [InlineData(true, "14", "1", "de_nuke", true)]    // another map of the series
    [InlineData(true, "14", "0", "de_mirage", true)]
    [InlineData(true, "15", "0", "de_nuke", true)]    // another match
    [InlineData(true, null, null, null, true)]
    [InlineData(true, "14", "0", "DE_NUKE", false)]
    public void IsForDifferentMatch(bool isLive, string? matchId, string? mapNumber, string? map, bool expected) =>
        Assert.Equal(expected, BackupLogic.IsForDifferentMatch(isLive, 14, 0, "de_nuke", matchId, mapNumber, map));

    [Theory]
    [InlineData("2", 2)]
    [InlineData("0", 0)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("x", 0)]
    [InlineData("-1", 0)]
    public void ParseCount(string? value, int expected) => Assert.Equal(expected, BackupLogic.ParseCount(value));

    [Theory]
    [InlineData(true, true, true, true)]     // queued in warmup of a live match, warmup ended: stale
    [InlineData(false, false, true, false)]  // loadbackup after a server restart: waits for the ready-up
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]   // nothing queued
    public void DropQueuedRestoreOnWarmupEnd(bool live, bool started, bool pending, bool expected) =>
        Assert.Equal(expected, BackupLogic.ShouldDropQueuedRestoreOnWarmupEnd(live, started, pending));

    [Theory]
    [InlineData(true, true, 1, 0, true)]    // wingman match after a restart with +game_mode 1
    [InlineData(true, true, 2, 0, false)]
    [InlineData(true, false, 1, 0, false)]  // 5v5 match in 5v5 mode
    [InlineData(true, false, 2, 0, true)]
    [InlineData(true, false, 1, 1, true)]   // wrong game_type
    [InlineData(false, false, 2, 0, false)] // wingman pug, no match loaded
    [InlineData(false, true, 1, 0, false)]
    public void GameModeReloadRequired(bool loaded, bool wingman, int mode, int type, bool expected) =>
        Assert.Equal(expected, BackupLogic.IsGameModeReloadRequired(loaded, wingman, mode, type));

    [Theory]
    [InlineData("de_nuke", "de_inferno", false, "de_nuke")]
    [InlineData("de_nuke", "de_inferno", true, "de_nuke")]
    [InlineData("de_inferno", "de_inferno", false, null)]   // 5v5 on the same map: restored without a reload
    [InlineData("de_inferno", "de_inferno", true, "de_inferno")]
    [InlineData(null, "de_inferno", false, null)]
    [InlineData(null, "de_inferno", true, "de_inferno")]
    public void RestoreMapToLoad(string? backupMap, string currentMap, bool reload, string? expected) =>
        Assert.Equal(expected, BackupLogic.GetRestoreMapToLoad(backupMap, currentMap, reload));

    [Fact]
    public void CutOffCopyOfRealFileIsIncomplete()
    {
        for (int length = 1; length < Complete.TrimEnd().Length; length++)
        {
            Assert.False(BackupLogic.IsCompleteValveBackup(Complete[..length]), $"length {length}");
        }
    }

    // Matchdesk (src/server/match-backups.ts, restore/route.ts) reads round backups with these; a prelive file must not match them.
    private static readonly System.Text.RegularExpressions.Regex PanelBackupFile = new(@"^matchzy_(-?\d+)_(\d+)_round(\d+)\.json$");
    private static readonly System.Text.RegularExpressions.Regex PanelBackupLine = new(@"matchzy_(\d+)_(\d+)_round(\d+)\.json\s+\d{4}-\d\d-\d\d (\d\d:\d\d):\d\d\s.*\s(\d+)\s+(\d+)\s*$");

    [Fact]
    public void PreliveFileNameUsesTheRoundBackupMapNumber()
    {
        Assert.Equal("matchzy_14_1_prelive.json", BackupLogic.PreliveFileName(14, 1));
        Assert.False(PanelBackupFile.IsMatch(BackupLogic.PreliveFileName(14, 1)));
    }

    [Fact]
    public void IsPreliveBackup()
    {
        Assert.True(BackupLogic.IsPreliveBackup(new Dictionary<string, string> { ["backup_type"] = "prelive" }));
        Assert.False(BackupLogic.IsPreliveBackup(new Dictionary<string, string> { ["round"] = "05", ["valve_backup"] = "" }));
        Assert.False(BackupLogic.IsPreliveBackup(new Dictionary<string, string> { ["backup_type"] = "round" }));
    }

    [Theory]
    [InlineData("14", 1, 3, "knife,knife,knife", "1", true)]
    [InlineData("14", 2, 3, "team1_ct,team1_t,team2_ct", null, true)]     // no "mapnumber": the match config decides
    [InlineData("14", 1, 3, "knife,team2_t,knife", "1", true)]
    [InlineData("14", 0, 1, "team1_t", "0", true)]
    [InlineData(null, 1, 3, "knife,knife,knife", "1", false)]
    [InlineData("abc", 1, 3, "knife,knife,knife", "1", false)]
    [InlineData("14", 3, 3, "knife,knife,knife", "3", false)]     // past the last map
    [InlineData("14", -1, 3, "knife,knife,knife", "-1", false)]
    [InlineData("14", 1, 3, "knife", "1", false)]     // no map side for the map
    [InlineData("14", 1, 3, "knife,knife,knife", "2", false)]     // file and config disagree
    [InlineData("14", 1, 3, "knife,team1_CT,knife", "1", false)]     // unknown map side
    [InlineData("14", 1, 3, "knife,,knife", "1", false)]
    public void PreliveError(string? matchId, int mapNumber, int maps, string sides, string? fileMapNumber, bool valid) =>
        Assert.Equal(valid, BackupLogic.GetPreliveError(matchId, mapNumber, maps, sides.Split(','), fileMapNumber) == null);

    [Theory]
    [InlineData(false, "", "matchzy_14_1_prelive.json", false)]     // warmup after a restart: loads at once
    [InlineData(true, "", "matchzy_14_1_prelive.json", true)]
    [InlineData(true, "matchzy_14_2_prelive.json", "matchzy_14_1_prelive.json", true)]
    [InlineData(true, "matchzy_14_1_prelive.json", "matchzy_14_1_prelive.json", false)]     // repeated
    public void PreliveNeedsConfirm(bool matchStarted, string confirmFile, string file, bool expected) =>
        Assert.Equal(expected, BackupLogic.PreliveNeedsConfirm(matchStarted, confirmFile, file));

    [Fact]
    public void PreliveListLine()
    {
        var data = new Dictionary<string, string>
        {
            ["backup_type"] = "prelive",
            ["timestamp"] = "2026-12-14 18:05:11",
            ["team1_name"] = "Alpha",
            ["team2_name"] = "Bravo",
            ["map_name"] = "de_inferno",
            ["team1_series_score"] = "1",
            ["team2_series_score"] = "0",
        };
        string line = BackupLogic.PreliveListLine("C:\\cs2\\csgo\\MatchZyDataBackup\\matchzy_14_1_prelive.json", data);
        Assert.Equal("C:\\cs2\\csgo\\MatchZyDataBackup\\matchzy_14_1_prelive.json 2026-12-14 18:05:11 Alpha Bravo de_inferno prelive 1 0", line);
        Assert.False(PanelBackupLine.IsMatch(line));
        Assert.True(PanelBackupLine.IsMatch("C:\\x\\matchzy_14_0_round21.json 2026-12-14 17:40:02 Alpha Bravo de_mirage 12 9"));
    }
}
