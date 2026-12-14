using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using Newtonsoft.Json.Linq;
using System.Text.Json.Serialization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Modules.Utils;

namespace MatchZy
{

    public class Team 
    {
        [JsonPropertyName("id")]
        public string id = "";

        [JsonPropertyName("teamname")]
        public required string teamName;

        [JsonPropertyName("teamflag")]
        public string teamFlag = "";

        [JsonPropertyName("teamtag")]
        public string teamTag = "";

        [JsonPropertyName("teamplayers")]
        public JToken? teamPlayers;

        // Coaches from the match config ("coaches"): made coach when they join. Saved in round backups with the team.
        [JsonPropertyName("teamcoaches")]
        public JToken? teamCoaches;

        [JsonIgnore, Newtonsoft.Json.JsonIgnore]
        public HashSet<CCSPlayerController> coach = [];

        [JsonPropertyName("seriesscore")]
        public int seriesScore = 0;
    }

    public partial class MatchZy
    {
        [ConsoleCommand("css_coach", "Sets coach for the requested team")]
        public void OnCoachCommand(CCSPlayerController? player, CommandInfo command) 
        {
            HandleCoachCommand(player, command.ArgString);
        }

        [ConsoleCommand("css_uncoach", "Sets coach for the requested team")]
        public void OnUnCoachCommand(CCSPlayerController? player, CommandInfo? command)
        {
            if (player == null || !player.PlayerPawn.IsValid) return;
            if (isPractice) {
                ReplyToUserCommand(player, "Uncoach command can only be used in match mode!");
                return;
            }
            Team? configuredTeam = GetConfiguredCoachTeam(player);
            if (configuredTeam != null && configuredTeam.coach.Contains(player)) {
                ReplyToUserCommand(player, Localizer["matchzy.coach.cannotuncoach", configuredTeam.teamName]);
                return;
            }

            if (matchzyTeam1.coach.Contains(player)) {
                player.Clan = "";
                matchzyTeam1.coach.Remove(player);
                SetPlayerVisible(player);
            }
            else if (matchzyTeam2.coach.Contains(player)) {
                player.Clan = "";
                matchzyTeam2.coach.Remove(player);
                SetPlayerVisible(player);
            }
            else {
                ReplyToUserCommand(player, "You are not coaching any team!");
                return;
            }

            if (player.InGameMoneyServices != null) player.InGameMoneyServices.Account = 0;

            ReplyToUserCommand(player, "You are now not coaching any team!");

            // Back to being a player: one more than players_per_team waits in spectator.
            if ((isMatchSetup || isVeto) && !IsTeamWhitelistEmpty())
            {
                SwitchPlayerTeam(player, GetPlacementTeam(player, true));
            }
        }

        [ConsoleCommand("matchzy_addplayer", "Adds player to the provided team")]
        [ConsoleCommand("get5_addplayer", "Adds player to the provided team")]
        public void OnAddPlayerCommand(CCSPlayerController? player, CommandInfo? command)
        {
            if (player != null || command == null) return;
            if (!isMatchSetup) {
                command.ReplyToCommand("No match is setup!");
                return;
            }
            if (IsHalfTimePhase())
            {
                command.ReplyToCommand("Cannot add players during halftime. Please wait until the next round starts.");
                return;
            }
            if (command.ArgCount < 3)
            {
                command.ReplyToCommand("Usage: matchzy_addplayer <steam64> <team> \"<name>\"");
                return; 
            }

            string playerSteamId = command.ArgByIndex(1);
            string playerTeam = command.ArgByIndex(2);
            string playerName = command.ArgByIndex(3);
            bool success;
            if (playerTeam == "team1")
            {
                success = AddPlayerToTeam(playerSteamId, playerName, matchzyTeam1.teamPlayers);
            } else if (playerTeam == "team2")
            {
                success = AddPlayerToTeam(playerSteamId, playerName, matchzyTeam2.teamPlayers);
            } else if (playerTeam == "spec")
            {
                success = AddPlayerToTeam(playerSteamId, playerName, matchConfig.Spectators);
            } else 
            {
                command.ReplyToCommand("Unknown team: must be one of team1, team2, spec");
                return; 
            }
            if (!success)
            {
                command.ReplyToCommand($"Failed to add player {playerName} to {playerTeam}. They may already be on a team or you provided an invalid Steam ID.");
                return;
            }
            command.ReplyToCommand($"Player {playerName} added to {playerTeam} successfully!");

            // A player already on the server (e.g. kept as a spectator by matchzy_unknown_player_action) goes to the new team
            // right away, without reconnecting.
            if (ulong.TryParse(playerSteamId, out ulong addedSteamId))
            {
                CCSPlayerController? addedPlayer = Utilities.GetPlayerFromSteamId(addedSteamId);
                if (addedPlayer != null && addedPlayer.IsValid && !addedPlayer.IsBot && !addedPlayer.IsHLTV && addedPlayer.Connected == PlayerConnectedState.Connected)
                {
                    CsTeam placedTeam = GetPlacementTeam(addedPlayer, true);
                    SwitchPlayerTeam(addedPlayer, placedTeam);
                    if (playerTeam != "spec" && placedTeam == CsTeam.Spectator)
                    {
                        command.ReplyToCommand($"The side of {playerTeam} already has {matchConfig.PlayersPerTeam} players: {playerName} stays in spectator until a slot frees up.");
                    }
                }
            }
        }

        [ConsoleCommand("matchzy_removeplayer", "Removes the player from all the teams")]
        [ConsoleCommand("get5_removeplayer", "Removes the player from all the teams")]
        [CommandHelper(minArgs: 1, usage: "<steam64>")]
        public void OnRemovePlayerCommand(CCSPlayerController? player, CommandInfo? command)
        {
            if (player != null || command == null) return;
            if (!isMatchSetup) {
                command.ReplyToCommand("No match is setup!");
                return;
            }
            if (IsHalfTimePhase())
            {
                command.ReplyToCommand("Cannot remove players during halftime. Please wait until the next round starts.");
                return;
            }

            string arg = command.GetArg(1);

            if (!ulong.TryParse(arg, out ulong steamId))
            {
                command.ReplyToCommand($"Invalid Steam64");
            }

            bool success = RemovePlayerFromTeam(steamId.ToString());
            if (success)
            {
                command.ReplyToCommand($"Successfully removed player {steamId}");
                benchedPlayers.Remove(steamId);
                CCSPlayerController? removedPlayer = Utilities.GetPlayerFromSteamId(steamId);
                if (IsPlayerValid(removedPlayer))
                {
                    // A coach from the config's "coaches" stops coaching; also listed in "players", they play for the team.
                    if (matchzyTeam1.coach.Remove(removedPlayer!) | matchzyTeam2.coach.Remove(removedPlayer!))
                    {
                        removedPlayer!.Clan = "";
                        SetPlayerVisible(removedPlayer);
                    }
                    if (GetRosterTeam(removedPlayer!) != null || GetConfiguredCoachTeam(removedPlayer!) != null)
                    {
                        SwitchPlayerTeam(removedPlayer!, GetPlacementTeam(removedPlayer!, true));
                    }
                    else if (GetUnknownPlayerAction() == UnknownPlayerAction.Spectator)
                    {
                        MoveUnknownPlayerToSpectator(removedPlayer!);
                    }
                    else
                    {
                        Log($"Kicking player {removedPlayer!.PlayerName} - Not a player in this game (removed).");
                        PrintToAllChat($"Kicking player {removedPlayer!.PlayerName} - Not a player in this game.");
                        KickPlayer(removedPlayer);
                    }
                }
            }
            else
            {
                command.ReplyToCommand($"Player {steamId} not found in any team or the Steam ID was invalid.");
            }
        }

        public bool AddPlayerToTeam(string steamId, string name, JToken? team)
        {
            // A configured coach stays a coach: matchzy_removeplayer first.
            if (MatchConfigJson.IsInRoster(matchzyTeam1.teamCoaches, steamId) || MatchConfigJson.IsInRoster(matchzyTeam2.teamCoaches, steamId)) return false;
            if (matchzyTeam1.teamPlayers != null && matchzyTeam1.teamPlayers[steamId] != null) return false;
            if (matchzyTeam2.teamPlayers != null && matchzyTeam2.teamPlayers[steamId] != null) return false;
            if (matchConfig.Spectators != null && matchConfig.Spectators[steamId] != null) return false;

            if (team is JObject jObjectTeam)
            {
                jObjectTeam.Add(steamId, name);
                LoadClientNames();
                return true;
            }
            else if (team is JArray jArrayTeam)
            {
                jArrayTeam.Add(name);
                LoadClientNames();
                return true;
            }
            return false;
        }

        public bool RemovePlayerFromTeam(string steamId)
        {
            // Coaches first: one also listed in "players" stays in the team as a player.
            List<JToken?> teams = [matchzyTeam1.teamCoaches, matchzyTeam2.teamCoaches, matchzyTeam1.teamPlayers, matchzyTeam2.teamPlayers, matchConfig.Spectators];

            foreach (var team in teams)
            {
                if (team is null) continue;
                if (team is JObject jObjectTeam)
                {
                    if (jObjectTeam.Remove(steamId)) return true;
                }
                else if (team is JArray jArrayTeam)
                {
                    JToken? entry = jArrayTeam.FirstOrDefault(item => item.ToString() == steamId);
                    if (entry != null)
                    {
                        entry.Remove();
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
