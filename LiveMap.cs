using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Memory;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;

namespace MatchZy
{
    // Positions of the players, the bomb and the grenades for a referee's live map in a panel. Sent to the remote log URL a few
    // times a second, only while the panel keeps asking (matchzy_live_map), so a match nobody watches costs nothing.
    public partial class MatchZy
    {
        private const float LiveMapInterval = 0.25f;
        private const int LiveMapMaxSeconds = 60;
        private const int LiveMapMaxFires = 32;

        private static readonly Dictionary<string, string> liveMapGrenades = new()
        {
            { "smokegrenade_projectile", "smoke" },
            { "flashbang_projectile", "flash" },
            { "hegrenade_projectile", "he" },
            { "molotov_projectile", "fire" },
            { "incendiarygrenade_projectile", "fire" },
            { "decoy_projectile", "decoy" },
        };

        private long liveMapUntil = 0; // Environment.TickCount64
        private CounterStrikeSharp.API.Modules.Timers.Timer? liveMapTimer = null;
        private int liveMapSending = 0;
        // Indexes of the grenades, fires and bombs, so that not all entities have to be searched for every frame.
        private readonly HashSet<uint> liveMapEntities = new();

        [ConsoleCommand("matchzy_live_map", "Sends positions for a live map to the remote log URL for this many seconds (at most 60). The panel repeats it while somebody watches. 0 = stop")]
        public void LiveMapCommand(CCSPlayerController? player, CommandInfo command)
        {
            if (player != null) return;
            if (!int.TryParse(command.ArgByIndex(1), out int seconds)) seconds = 0;
            seconds = Math.Clamp(seconds, 0, LiveMapMaxSeconds);
            if (seconds > 0 && (!isMatchSetup || string.IsNullOrEmpty(matchConfig.RemoteLogURL)))
            {
                command.ReplyToCommand("live_map: no match with a remote log URL");
                return;
            }
            if (seconds == 0)
            {
                StopLiveMap();
            }
            else
            {
                liveMapUntil = Environment.TickCount64 + seconds * 1000L;
                if (liveMapTimer == null)
                {
                    liveMapEntities.Clear();
                    foreach (var entity in Utilities.GetAllEntities()) TrackLiveMapEntity(entity);
                    liveMapTimer = AddTimer(LiveMapInterval, SendLiveMap, TimerFlags.REPEAT);
                }
            }
            // The match tells the panel whose frames these are: a restored match may run on another server than its URL says.
            command.ReplyToCommand($"live_map: {seconds} {liveMatchId}");
        }

        private void StopLiveMap()
        {
            liveMapUntil = 0;
            liveMapTimer?.Kill();
            liveMapTimer = null;
            liveMapEntities.Clear();
        }

        private void RegisterLiveMapHandlers()
        {
            RegisterListener<Listeners.OnEntitySpawned>(TrackLiveMapEntity);
            RegisterListener<Listeners.OnEntityDeleted>(entity =>
            {
                if (liveMapTimer != null) liveMapEntities.Remove(entity.Index);
            });
        }

        private void TrackLiveMapEntity(CEntityInstance entity)
        {
            if (Environment.TickCount64 > liveMapUntil) return;
            if (entity == null || !entity.IsValid) return;
            string name = entity.DesignerName;
            if (liveMapGrenades.ContainsKey(name) || name is "inferno" or "planted_c4" or "weapon_c4") liveMapEntities.Add(entity.Index);
        }

        private void SendLiveMap()
        {
            if (Environment.TickCount64 > liveMapUntil || !isMatchSetup)
            {
                StopLiveMap();
                return;
            }
            // The last one is still on its way: this one is left out, the next one will be newer anyway.
            if (Interlocked.CompareExchange(ref liveMapSending, 1, 0) != 0) return;
            try
            {
                LiveMapEvent frame = GetLiveMapFrame();
                RemoteLogTarget target = CurrentRemoteLogTarget();
                Task.Run(async () =>
                {
                    try
                    {
                        await PostLiveMap(frame, target);
                    }
                    catch
                    {
                        // Not logged: it would be four lines a second while the panel is down.
                    }
                    finally
                    {
                        Interlocked.Exchange(ref liveMapSending, 0);
                    }
                });
            }
            catch (Exception e)
            {
                Interlocked.Exchange(ref liveMapSending, 0);
                StopLiveMap();
                Log($"[SendLiveMap FATAL] Stopped: {e.Message}");
            }
        }

        private static async Task PostLiveMap(LiveMapEvent frame, RemoteLogTarget target)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, target.Url)
            {
                Content = new StringContent(JsonSerializer.Serialize(frame), Encoding.UTF8, "application/json")
            };
            if (!string.IsNullOrEmpty(target.HeaderKey) && !string.IsNullOrEmpty(target.HeaderValue))
            {
                request.Headers.TryAddWithoutValidation(target.HeaderKey, target.HeaderValue);
            }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var response = await eventHttpClient.SendAsync(request, timeout.Token);
        }

        private LiveMapEvent GetLiveMapFrame()
        {
            var frame = new LiveMapEvent
            {
                MatchId = liveMatchId,
                Map = Server.MapName,
                Time = Environment.TickCount64,
            };

            // teamSides are swapped at the end of a half, the players only when the next round starts (see GetTeamsScore).
            bool team1Ct = teamSides[matchzyTeam1] == "CT";
            if (sidesSwappedBeforeGame && (GetGameRules().RoundWinStatus != 0 || IsHalfTimePhase())) team1Ct = !team1Ct;

            var slots = new Dictionary<uint, int>(); // pawn -> player
            foreach (var player in Utilities.GetPlayers())
            {
                if (!player.IsValid || player.IsHLTV || player.TeamNum is not ((byte)CsTeam.Terrorist or (byte)CsTeam.CounterTerrorist)) continue;
                if (matchzyTeam1.coach.Contains(player) || matchzyTeam2.coach.Contains(player)) continue;
                var pawn = player.PlayerPawn.Value;
                var origin = pawn is { IsValid: true } ? pawn.AbsOrigin : null;
                if (pawn == null || origin == null) continue;
                slots[pawn.Index] = player.Slot;
                frame.Players.Add(new LiveMapPlayer
                {
                    Slot = player.Slot,
                    Name = player.PlayerName,
                    Team = (player.TeamNum == (byte)CsTeam.CounterTerrorist) == team1Ct ? "team1" : "team2",
                    X = Whole(origin.X),
                    Y = Whole(origin.Y),
                    Z = Whole(origin.Z),
                    Yaw = Whole(pawn.EyeAngles.Y),
                    Health = pawn.LifeState == (byte)LifeState_t.LIFE_ALIVE ? Math.Max(1, pawn.Health) : 0,
                });
            }

            foreach (uint index in liveMapEntities.ToArray())
            {
                try
                {
                    AddLiveMapEntity(frame, index, slots);
                }
                catch (Exception e)
                {
                    // One grenade less instead of no map. Not looked at again, so it is logged once.
                    liveMapEntities.Remove(index);
                    Log($"[GetLiveMapFrame] Entity {index} left out: {e.Message}");
                }
            }
            return frame;
        }

        private void AddLiveMapEntity(LiveMapEvent frame, uint index, Dictionary<uint, int> slots)
        {
            var entity = Utilities.GetEntityFromIndex<CBaseEntity>((int)index);
            if (entity == null || !entity.IsValid)
            {
                liveMapEntities.Remove(index);
                return;
            }
            string name = entity.DesignerName;
            if (liveMapGrenades.TryGetValue(name, out string? kind))
            {
                var origin = entity.AbsOrigin;
                if (origin == null) return;
                // An HE stays for five more seconds after the explosion.
                if (kind != "smoke" && new CBaseCSGrenadeProjectile(entity.Handle).ExplodeEffectTickBegin > 0) return;
                frame.Grenades.Add(new LiveMapGrenade
                {
                    Id = index,
                    Kind = kind,
                    X = Whole(origin.X),
                    Y = Whole(origin.Y),
                    Z = Whole(origin.Z),
                    Active = kind == "smoke" && new CSmokeGrenadeProjectile(entity.Handle).DidSmokeEffect,
                });
            }
            else if (name == "inferno") AddLiveMapFires(frame, index, new CInferno(entity.Handle));
            // A planted bomb comes first: the weapon may be there for a moment longer.
            else if (name == "planted_c4") frame.Bomb = PlantedBomb(new CPlantedC4(entity.Handle), slots) ?? frame.Bomb;
            else if (name == "weapon_c4") frame.Bomb ??= LooseBomb(entity, slots);
            else liveMapEntities.Remove(index); // the index belongs to something else by now
        }

        private static void AddLiveMapFires(LiveMapEvent frame, uint index, CInferno inferno)
        {
            var origin = inferno.AbsOrigin;
            if (inferno.InPostEffectTime || origin == null) return;
            // inferno.FirePositions throws: a Span cannot hold the Vector class.
            var positions = Schema.GetFixedArray<System.Numerics.Vector3>(inferno.Handle, "CInferno", "m_firePositions", 64);
            var burning = inferno.FireIsBurning;
            int count = Math.Min(inferno.FireCount, Math.Min(positions.Length, burning.Length));
            var fires = new List<int[]>();
            for (int i = 0; i < count && fires.Count < LiveMapMaxFires; i++)
            {
                if (burning[i]) fires.Add([Whole(positions[i].X), Whole(positions[i].Y)]);
            }
            if (fires.Count == 0) return;
            frame.Grenades.Add(new LiveMapGrenade
            {
                Id = index,
                Kind = "fire",
                X = Whole(origin.X),
                Y = Whole(origin.Y),
                Z = Whole(origin.Z),
                Active = true,
                Fires = fires,
            });
        }

        private static LiveMapBomb? PlantedBomb(CPlantedC4 bomb, Dictionary<uint, int> slots)
        {
            var origin = bomb.AbsOrigin;
            if (origin == null) return null;
            string state = bomb.BombDefused ? "defused" : bomb.HasExploded ? "exploded" : "planted";
            bool defusing = state == "planted" && bomb.BeingDefused;
            return new LiveMapBomb
            {
                State = state,
                X = Whole(origin.X),
                Y = Whole(origin.Y),
                Z = Whole(origin.Z),
                Left = state == "planted" ? SecondsUntil(bomb.C4Blow) : null,
                Defuse = defusing ? SecondsUntil(bomb.DefuseCountDown) : null,
                Slot = defusing && bomb.BombDefuser.Value is { } pawn && slots.TryGetValue(pawn.Index, out int slot) ? slot : null,
            };
        }

        private static LiveMapBomb? LooseBomb(CBaseEntity bomb, Dictionary<uint, int> slots)
        {
            if (bomb.OwnerEntity.Value is { IsValid: true } owner)
            {
                return slots.TryGetValue(owner.Index, out int slot) ? new LiveMapBomb { State = "carried", Slot = slot } : null;
            }
            var origin = bomb.AbsOrigin;
            return origin == null ? null : new LiveMapBomb { State = "dropped", X = Whole(origin.X), Y = Whole(origin.Y), Z = Whole(origin.Z) };
        }

        private static int Whole(float value) => float.IsFinite(value) ? (int)MathF.Round(value) : 0;
        private static float SecondsUntil(float time) => MathF.Round(MathF.Max(0, time - Server.CurrentTime), 1);
    }
}

public class LiveMapEvent
{
    [JsonPropertyName("event")]
    public string EventName { get; } = "live_map";

    [JsonPropertyName("matchid")]
    public required long MatchId { get; init; }

    [JsonPropertyName("map")]
    public required string Map { get; init; }

    // Milliseconds of the server's own clock, only to tell how far apart two frames are.
    [JsonPropertyName("t")]
    public required long Time { get; init; }

    [JsonPropertyName("players")]
    public List<LiveMapPlayer> Players { get; } = new();

    [JsonPropertyName("grenades")]
    public List<LiveMapGrenade> Grenades { get; } = new();

    [JsonPropertyName("bomb")]
    public LiveMapBomb? Bomb { get; set; }
}

public class LiveMapPlayer
{
    [JsonPropertyName("slot")]
    public required int Slot { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    // team1 / team2
    [JsonPropertyName("team")]
    public required string Team { get; init; }

    [JsonPropertyName("x")]
    public required int X { get; init; }

    [JsonPropertyName("y")]
    public required int Y { get; init; }

    [JsonPropertyName("z")]
    public required int Z { get; init; }

    [JsonPropertyName("yaw")]
    public required int Yaw { get; init; }

    // 0 = dead
    [JsonPropertyName("hp")]
    public required int Health { get; init; }
}

public class LiveMapGrenade
{
    [JsonPropertyName("id")]
    public required uint Id { get; init; }

    // smoke, flash, he, fire, decoy
    [JsonPropertyName("kind")]
    public required string Kind { get; init; }

    [JsonPropertyName("x")]
    public required int X { get; init; }

    [JsonPropertyName("y")]
    public required int Y { get; init; }

    [JsonPropertyName("z")]
    public required int Z { get; init; }

    // A standing smoke or a burning fire; false while it flies
    [JsonPropertyName("on")]
    public required bool Active { get; init; }

    // [x, y] of every flame
    [JsonPropertyName("fires")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Fires { get; init; }
}

public class LiveMapBomb
{
    // carried, dropped, planted, defused, exploded
    [JsonPropertyName("state")]
    public required string State { get; init; }

    [JsonPropertyName("x")]
    public int X { get; init; }

    [JsonPropertyName("y")]
    public int Y { get; init; }

    [JsonPropertyName("z")]
    public int Z { get; init; }

    // Who carries or defuses it
    [JsonPropertyName("slot")]
    public int? Slot { get; init; }

    // Seconds until it explodes
    [JsonPropertyName("left")]
    public float? Left { get; init; }

    // Seconds until it is defused
    [JsonPropertyName("defuse")]
    public float? Defuse { get; init; }
}
