MatchZy - Match Plugin for CS2!
==============

**English** | [Русский](README.ru.md)

MatchZy is a plugin for CS2 (Counter Strike 2) for running and managing practice/pugs/scrims/matches with easy configuration!

> **This is a fork** of [shobhit-pathak/MatchZy](https://github.com/shobhit-pathak/MatchZy) for LAN tournaments, used by [Matchdesk](https://github.com/a3v4r/Matchdesk). The fork notes come first; everything from "Feature Highlights" on is the original description.

## What is different from the original

- **Russian by default.** Messages use `matchzy_language` (`cfg/MatchZy/config.cfg`, default `ru`) instead of the CounterStrikeSharp `ServerLanguage`. Set `en` or any other file name from `lang/`, or leave it empty to follow `ServerLanguage` as the original does.
- **Works on Windows servers.** Demo recording (`tv_record`) and round backups (`mp_backup_*`) use paths relative to `csgo/`. CS2 on Windows rejects absolute paths, so with the original no demo and no round backup is written there.
- **Round restore for matches without a config.** `get5_status` also reports a match started with `.ready` or `css_start` (state, match id, round, scores), so a panel can list and restore its round backups.
- **A server restart between maps keeps the series.** When a map of a BO3/BO5 ends and the series goes on, MatchZy writes `csgo/MatchZyDataBackup/matchzy_<matchid>_<mapnumber>_prelive.json` next to the round backups: `<mapnumber>` is the next map (0-based, as in round backup names), and the file holds the match config, both teams with their series score, the map name, its side from `map_sides` (`map_side`, `knife`) and `"backup_type": "prelive"`, without round data. `matchzy_loadbackup matchzy_<matchid>_<mapnumber>_prelive.json` replaces whatever is loaded with that match and series score, changes to that map and puts it into warmup as after a normal map end: the ready-up (`.ready` or `css_start`) starts the knife round or the map with its sides, and the series ends correctly after it. `get5_status` then reports `warmup`, the map number and the series score. `matchzy_listbackups` lists the file as `<file> <timestamp> <team1> <team2> <map> prelive <series1> <series2>` (round backup lines are unchanged). Players get their names from the config again (`players` / `spectators`). In a started match (knife round, side selection, live) the command is refused with a message and loads only when the same file is given again. Once the map has gone live, use its round backups instead; the prelive file stays on disk.
- **More in `get5_status` for panels:** `round_clock` with the in-game timer (phase and seconds left), and the right team scores during the halftime break.
- **Settings from `config.cfg` always apply.** It runs on the next frame after the plugin loads; on a cold server start the original could run it too early and silently ignore the settings.
- **Tournament defaults:** 4 tactical timeouts of 20 s per map and none added in overtime (`live.cfg`); one technical pause per team per map, which either team can end after 15 minutes; neutral `[Server]` chat prefix and `{TEAM1} vs {TEAM2}` hostname; no credits message at match start.
- **Whitelist:** a match config with an empty player list lets everyone in instead of kicking them.
- **Players not in the rosters become spectators instead of being kicked** (`matchzy_unknown_player_action`, default `spectator`). A player who is not in the loaded match's rosters (nor in its `spectators`) is moved to spectator and kept there: picking a team, auto-balance and later checks do not put the player on a team or kick them. `matchzy_addplayer <steam64> <team1|team2|spec> "<name>"` moves a player who is on the server to that team right away, without reconnecting, and `matchzy_removeplayer <steam64>` moves the player to spectator instead of kicking. `kick` brings back the original behaviour. The setting can also be changed from a match config's `cvars`.
- **Team size limit and coaches in the match config.** In a match with rosters, a side takes at most `players_per_team` players of its team (default 5; coaches and bots are not counted). Slots go to whoever joins the side first. A roster player beyond the limit (e.g. a substitute) stays in spectators and is told why; joining the side is refused until a slot frees up, then they join it from the team menu (they are not moved in automatically). A roster player on the side can give up their slot by going to spectators (team menu / `jointeam 1`), e.g. a substitute who joined before a starter; a player waiting in spectators stays there on the next map of a series until they join the side. `matchzy_removeplayer <steamid>` on a configured coach removes them from `coaches`: if they are also in `players` they play for the team, otherwise they are treated as an unknown player. `matchzy_addplayer` refuses a configured coach (remove them first). Coaches do not need to `.ready` (as in Get5). `team1` / `team2` can have `"coaches"` like Get5, in the same format as `"players"` (an object of SteamID64s and names, or an array of SteamID64s). A configured coach is made coach (as with `.coach`) whenever they join, also after a reconnect or a round restore (the list is saved in round backups), never takes a player slot and cannot `.uncoach`. A SteamID64 listed in both `players` and `coaches` is a coach. In wingman, where coaching is not possible, configured coaches stay in spectators.
- **Referee control of the knife round.** `matchzy_side_decision <stay|switch|ct|t>` (chat: `.sidedecision`) decides the side for the knife winner while they are choosing; `ct` / `t` is the side the knife winner gets, `swap` = `switch`. `matchzy_skip_knife` (chat: `.skipknife`) ends a running knife round and starts the match with the current sides. Both work from the server console / RCON and reply there, also when used in the wrong phase; in chat they need `@css/config`. An admin pause of the knife round or side selection is lifted when the match goes live. `matchzy_side_selection_timeout` (Get5's `get5_time_to_make_knife_decision`, default 0 = no limit): seconds the knife winner has to choose before they stay on their side; a pause stops the countdown.

## Install

1. Install [Metamod:Source](https://www.sourcemm.net/downloads.php?branch=dev) and [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp/releases) (the `with-runtime` build).
2. Download `MatchZy-<version>.zip` from [Releases](https://github.com/a3v4r/MatchZy-Patched/releases) and extract it into `game/csgo` (it contains `addons/` and `cfg/`).
3. Restart the server. Settings are in `cfg/MatchZy/config.cfg`.

[Matchdesk](https://github.com/a3v4r/Matchdesk) installs and updates the plugin by itself.

[![Discord](https://discordapp.com/api/guilds/1169549878490304574/widget.png?style=banner2)](https://discord.gg/2zvhy9m7qg)

## Feature Highlights:

* Pug mode with simple commands to manage!
* Support of [Get5 Panel!](https://shobhit-pathak.github.io/MatchZy/get5/)
* Support BO1/BO3/BO5 and Veto when using Match configuration or Get5 Panel!
* [Setting up matches](https://shobhit-pathak.github.io/MatchZy/match_setup/) and locking players into their team
* Practice Mode with `.bot`, `.spawn`, `.ctspawn`, `.tspawn`, `.nobots`, `.rethrow`, `.last`, `.timer`, `.clear`, `.exitprac` and many more commands!
* Knife round (With expected logic, i.e., team with most players win. If same number of players, then team with HP advantage wins. If same HP, winner is decided randomly)
* Automatically starts demo recording and stop recording when match is ended (Make sure you have tv_enable 1)
* Automatically uploads demo on map end on the given URL.
* Players whitelisting (Thanks to [DEAFPS](https://github.com/DEAFPS)!)
* Coaching system
* Damage report after every round
* Support for round restore (Currently using the vanilla valve's backup system)
* Ability to create admin and allowing them access to admin commands
* Database Stats and CSV Stats! MatchZy stores data and stats of all the matches in a local SQLite database (MySQL Database is also supported!) and also creates a CSV file for detailed stats of every player in that match!
* Provides easy configuration
* And much more!!


## Documentation

## [shobhit-pathak.github.io/MatchZy/](https://shobhit-pathak.github.io/MatchZy/)

## Donation

Buy Me A Coffee:

[!["Buy Me A Coffee"](https://cdn.buymeacoffee.com/buttons/default-blue.png)](https://www.buymeacoffee.com/shobhitwd)

Steam Tradelink: 

https://steamcommunity.com/tradeoffer/new/?partner=194101533&token=1TI76S3p

## Want CS2 Server with MatchZy?

Buy it from DatHost (MatchZy can be installed directly on DatHost servers by using their 1-click installer from mods and plugins section!):
https://dathost.net/r/matchzy 

## License
MIT

## Credits and thanks!
* [Get5](https://github.com/splewis/get5) - A lot of functionalities and workings have been referred from Get5 and they did an amazing job for managing matches in CS:GO. Huge thanks to them!
* [G5V](https://github.com/PhlexPlexico/G5V) and [G5API](https://github.com/PhlexPlexico/G5API) - Amazing work with the web panel for managing the servers!
* [eBot](https://github.com/deStrO/eBot-CSGO) - Amazing job in CS:GO and then provided this great panel again in CS2 which is helping a lot of organizers now. Some logics have been referred from eBot as well!
* [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp/) - Amazing job with development of CSSharp which gave us a platform to build our own plugins and also sparked my interest in plugin development!
* [AlliedModders and community](https://alliedmods.net/) - They are the reason this whole plugin was possible! They are very helpful and inspire a lot!
* [LOTGaming](https://lotgaming.xyz/) - Helped me a lot with initial testing and provided servers on different systems and locations!
* [CHR15cs](https://github.com/CHR15cs) - Helped me a lot with the practice mode!
* [K4ryuu](https://github.com/K4ryuu) - Awesome job on damage report!
* [DEAFPS](https://github.com/DEAFPS) - Great contribution for Practice mode!
