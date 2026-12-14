using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;

namespace MatchZy
{
    // Admin commands for the knife round and the side decision after it, and the time limit of that decision.
    public partial class MatchZy
    {
        // Seconds the knife winner has to choose a side before they stay. 0 = no limit.
        public int sideSelectionTimeout = 0;
        private int sideSelectionSecondsUsed = 0;
        // Set by matchzy_skip_knife until the round_start after live.cfg's restart: the knife round may still end
        // (last kill, or the restart itself) after isMatchLive is set, and must not be handled as a live round.
        private bool knifeSkipRestartPending = false;

        [ConsoleCommand("matchzy_side_selection_timeout", "Seconds the knife winner has to choose a side; when the time runs out they stay. 0 = no limit. Default: 0")]
        [ConsoleCommand("get5_time_to_make_knife_decision", "Seconds the knife winner has to choose a side; when the time runs out they stay. 0 = no limit. Default: 0")]
        public void SideSelectionTimeoutCommand(CCSPlayerController? player, CommandInfo command)
        {
            if (player != null) return;
            if (int.TryParse(GetSettingArgument(command), out int seconds) && seconds >= 0) sideSelectionTimeout = seconds;
        }

        [ConsoleCommand("css_sidedecision", "Decides the side of the knife winner as an admin. Usage: .sidedecision <stay|switch|ct|t>")]
        [ConsoleCommand("matchzy_side_decision", "Decides the side of the knife winner as an admin. Usage: matchzy_side_decision <stay|switch|ct|t>")]
        public void OnSideDecisionCommand(CCSPlayerController? player, CommandInfo? command)
        {
            HandleSideDecisionCommand(player, command?.ArgCount > 1 ? command.ArgByIndex(1) : "");
        }

        // argument: stay / switch, or ct / t = the side the knife winner gets.
        public void HandleSideDecisionCommand(CCSPlayerController? player, string argument)
        {
            if (!IsPlayerAdmin(player, "css_sidedecision", "@css/config"))
            {
                SendPlayerNotAdminMessage(player);
                return;
            }
            if (!isSideSelectionPhase)
            {
                ReplyToUserCommand(player, Localizer[isKnifeRound ? "matchzy.knife.knifestillrunning" : "matchzy.knife.nosidedecision"]);
                return;
            }
            KnifeDecision? decision = KnifeDecisionLogic.Parse(argument, knifeWinner);
            if (decision == null)
            {
                ReplyToUserCommand(player, Localizer["matchzy.cc.usage", player == null ? "matchzy_side_decision <stay|switch|ct|t>" : ".sidedecision <stay|switch|ct|t>"]);
                return;
            }
            Log($"[HandleSideDecisionCommand] {player?.PlayerName ?? "Console"} decided {decision} for {knifeWinnerName} (knifeWinner: {knifeWinner}, argument: {argument})");
            string message = decision == KnifeDecision.Stay
                ? Localizer["matchzy.knife.admindecidedtostay", knifeWinnerName]
                : Localizer["matchzy.knife.admindecidedtoswitch", knifeWinnerName];
            PrintToAllChat(message);
            if (player == null) ReplyToUserCommand(player, message);
            ApplyKnifeDecision(decision.Value);
        }

        [ConsoleCommand("css_skipknife", "Ends the running knife round and starts the match with the current sides")]
        [ConsoleCommand("matchzy_skip_knife", "Ends the running knife round and starts the match with the current sides")]
        public void OnSkipKnifeCommand(CCSPlayerController? player, CommandInfo? command)
        {
            if (!IsPlayerAdmin(player, "css_skipknife", "@css/config"))
            {
                SendPlayerNotAdminMessage(player);
                return;
            }
            if (!isKnifeRound)
            {
                ReplyToUserCommand(player, Localizer[isSideSelectionPhase ? "matchzy.knife.knifeover" : "matchzy.knife.noknife"]);
                return;
            }
            Log($"[OnSkipKnifeCommand] {player?.PlayerName ?? "Console"} skipped the knife round.");
            // Cleared first: the knife round's round_end handler must not pick a winner for the round cut short by the restart.
            isKnifeRound = false;
            knifeSkipRestartPending = true;
            // Knife damage is normally shown and cleared when the knife ends; it must not go into the first live round's report.
            playerDamageInfo.Clear();
            string message = Localizer["matchzy.knife.adminskippedknife"];
            PrintToAllChat(message);
            if (player == null) ReplyToUserCommand(player, message);
            UnpauseBeforeLive();
            // live.cfg restarts the game (mp_restartgame 1), which also ends the knife round being played.
            StartLive();
        }

        private void ApplyKnifeDecision(KnifeDecision decision)
        {
            if (decision == KnifeDecision.Switch)
            {
                Server.ExecuteCommand("mp_swapteams;");
                SwapSidesInTeamData(true);
            }
            UnpauseBeforeLive();
            StartLive();
        }

        // An admin pause (.forcepause) of the knife round or side selection would otherwise carry into the live match,
        // with its reminder timer killed by StartLive.
        private void UnpauseBeforeLive()
        {
            if (!isPaused) return;
            Log("[UnpauseBeforeLive] Unpausing the match before it goes live.");
            UnpauseMatch();
        }

        // Runs every second: when the knife winner has not chosen a side within matchzy_side_selection_timeout, they stay.
        private void CheckSideSelectionTime()
        {
            try
            {
                if (!isSideSelectionPhase)
                {
                    sideSelectionSecondsUsed = 0;
                    return;
                }
                // A pause (.forcepause) stops the clock without resetting it.
                if (isPaused) return;
                sideSelectionSecondsUsed++;
                int? timeLeft = KnifeDecisionLogic.TimeLeft(sideSelectionTimeout, sideSelectionSecondsUsed);
                if (timeLeft == null) return;
                if (timeLeft > 0)
                {
                    if (ReadyTimeLogic.ShouldWarn(timeLeft.Value))
                    {
                        PrintToAllChat(Localizer["matchzy.knife.decisiontimeleft", knifeWinnerName, ReadyTimeLogic.FormatTime(timeLeft.Value)]);
                    }
                    return;
                }
                Log($"[CheckSideSelectionTime] {knifeWinnerName} did not choose a side within {sideSelectionTimeout}s and stays.");
                PrintToAllChat(Localizer["matchzy.knife.decisiontimedout", knifeWinnerName]);
                ApplyKnifeDecision(KnifeDecision.Stay);
            }
            catch (Exception e)
            {
                Log($"[CheckSideSelectionTime FATAL] An error occurred: {e.Message}");
            }
        }
    }
}
