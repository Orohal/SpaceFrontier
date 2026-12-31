using System.Numerics;
using SpaceFrontier.AI;
using SpaceFrontier.Combat;
using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Factions;
using SpaceFrontier.Missions;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// Authoritative, Godot-independent world simulation executed exclusively by the host.
/// Deterministic fixed-step design allows headless tests with ten simulated players
/// and later extraction into a dedicated server process.
/// </summary>
public sealed class SimulationWorld
{
    public const int MaxPlayers = 10;
    public static float FixedTickSeconds { get; set; } = 1f / 20f;

    private readonly object _sync = new();
    private readonly Dictionary<EntityId, PlayerCommand> _lastCommands = [];
    private readonly Dictionary<EntityId, long> _lastSequence = [];
    private readonly Dictionary<string, EntityId> _reconnectTokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _tokenExpiry = new(StringComparer.OrdinalIgnoreCase);
    public static readonly TimeSpan SessionTokenLifetime = TimeSpan.FromHours(24);
    private readonly List<string> _events = [];
    private float _fleetSpawnTimer;
    private readonly Random _random = new(42);

    public StationState Station { get; }
    public ResourceSet Resources { get; }
    public PermissionService Permissions { get; }
    public StationBuildService Builder { get; }
    public EconomyService Economy { get; }
    public CombatResolver Combat { get; }
    public AiController Ai { get; }
    public MissionService Missions { get; }
    public DiplomacyService Diplomacy { get; }
    public NpcFleetManager Fleets { get; }
    public FactionEconomyService FactionEconomy { get; }

    public Dictionary<EntityId, PlayerState> Players { get; } = [];
    public Dictionary<EntityId, ShipState> Ships { get; } = [];
    public long Tick { get; private set; }
    public double WorldTime { get; private set; }
    public bool WorldFrozen { get; set; }
    public IReadOnlyList<string> Events { get { lock (_sync) return _events.ToArray(); } }

    public SimulationWorld()
    {
        Station = new StationState();
        Station.Modules.Add(new StationModuleState { Type = ModuleType.CommandCenter });
        Station.Modules.Add(new StationModuleState { Type = ModuleType.Hangar, Position = new Vector3Like(18f, 0f, 0f) });
        Station.Modules.Add(new StationModuleState { Type = ModuleType.PowerPlant, Position = new Vector3Like(-18f, 0f, 0f) });
        Station.RecalculateCapacity();

        Resources = new ResourceSet { Alloy = 2500, Crystal = 400, Fuel = 1200, EnergyCells = 600, ResearchData = 120 };
        Permissions = new PermissionService();
        Builder = new StationBuildService(Station, Resources, Permissions);
        Economy = new EconomyService(Resources, Station, Permissions);
        Combat = new CombatResolver();
        Ai = new AiController();
        Missions = new MissionService(Resources, Permissions);
        Diplomacy = new DiplomacyService(FactionCatalog.Default);
        Fleets = new NpcFleetManager();
        FactionEconomy = new FactionEconomyService(Diplomacy);
    }

    public void Reset()
    {
        lock (_sync)
        {
            Players.Clear();
            Ships.Clear();
            Combat.Projectiles.Clear();
            Combat.Explosions.Clear();
            _events.Clear();
            _lastCommands.Clear();
            _lastSequence.Clear();
            _reconnectTokens.Clear();
            _tokenExpiry.Clear();
            Tick = 0;
            WorldTime = 0;
            WorldFrozen = false;
            _fleetSpawnTimer = 0;
            // Reinitialize station
            Station.Modules.Clear();
            Station.Modules.Add(new StationModuleState { Type = ModuleType.CommandCenter });
            Station.Modules.Add(new StationModuleState { Type = ModuleType.Hangar, Position = new Vector3Like(18f, 0f, 0f) });
            Station.Modules.Add(new StationModuleState { Type = ModuleType.PowerPlant, Position = new Vector3Like(-18f, 0f, 0f) });
            Station.RecalculateCapacity();
            // Reset resources
            Resources.Alloy = 2500;
            Resources.Crystal = 400;
            Resources.Fuel = 1200;
            Resources.EnergyCells = 600;
            Resources.ResearchData = 120;
            HostPlayerId = default;
        }
    }

    public EntityId HostPlayerId { get; private set; }

    public JoinResponse TryJoin(long peerId, string name, Guid reconnectToken)
    {
        lock (_sync)
        {
            if (WorldFrozen) return new JoinResponse(false, peerId, "", "Welt ist eingefroren", Players.Count);

            EntityId playerId;
            string tokenKey = reconnectToken.ToString();
            if (reconnectToken != Guid.Empty && _reconnectTokens.TryGetValue(tokenKey, out playerId) && Players.TryGetValue(playerId, out var returning))
            {
                if (_tokenExpiry.TryGetValue(tokenKey, out var expiry) && DateTimeOffset.UtcNow > expiry)
                {
                    _reconnectTokens.Remove(tokenKey);
                    _tokenExpiry.Remove(tokenKey);
                }
                else
                {
                    returning.PeerId = peerId;
                    returning.Connected = true;
                    returning.LastSeen = DateTimeOffset.UtcNow;
                    _tokenExpiry[tokenKey] = DateTimeOffset.UtcNow + SessionTokenLifetime;
                    _events.Add($"PlayerReconnected:{returning.Name}");
                    return new JoinResponse(true, peerId, playerId.ToString(), "Wiederverbindung", Players.Count);
                }
            }

            if (reconnectToken == Guid.Empty)
                return new JoinResponse(false, peerId, "", "Ungueltiges Sitzungstoken", Players.Count);

            // Fallback: if the client lost its token (new session/install), reclaim an existing
            // disconnected player with the same name instead of creating a duplicate.
            string normalizedName = string.IsNullOrWhiteSpace(name) ? "" : name.Trim();
            if (!string.IsNullOrEmpty(normalizedName))
            {
                var reclaim = Players.Values.FirstOrDefault(p =>
                    !p.Connected && string.Equals(p.Name, normalizedName, StringComparison.OrdinalIgnoreCase));
                if (reclaim is not null)
                {
                    // Remove old token mapping so the stale token cannot hijack this player later.
                    string oldTokenKey = reclaim.ReconnectToken.ToString();
                    _reconnectTokens.Remove(oldTokenKey);
                    _tokenExpiry.Remove(oldTokenKey);

                    reclaim.PeerId = peerId;
                    reclaim.Connected = true;
                    reclaim.LastSeen = DateTimeOffset.UtcNow;
                    reclaim.ReconnectToken = reconnectToken;
                    _reconnectTokens[tokenKey] = reclaim.Id;
                    _tokenExpiry[tokenKey] = DateTimeOffset.UtcNow + SessionTokenLifetime;
                    _events.Add($"PlayerReconnected:{reclaim.Name}");
                    return new JoinResponse(true, peerId, reclaim.Id.ToString(), "Wiederverbindung", Players.Count);
                }
            }

            // Reject duplicate names: if a player with this name is already connected, reject.
            if (Players.Values.Any(p => p.Connected && string.Equals(p.Name, normalizedName, StringComparison.OrdinalIgnoreCase)))
                return new JoinResponse(false, peerId, "", $"Spielername '{normalizedName}' ist bereits vergeben", Players.Count);

            if (Players.Count >= MaxPlayers)
                return new JoinResponse(false, peerId, "", "Maximale Spieleranzahl (10) erreicht", Players.Count);

            playerId = EntityId.New();
            if (Players.Count == 0) HostPlayerId = playerId;
            var role = Players.Count == 0 ? Role.StationCommander : Role.CrewMember;
            Permissions.SetRole(playerId, role);

            var player = new PlayerState
            {
                Id = playerId,
                Name = string.IsNullOrWhiteSpace(name) ? $"Spieler-{Players.Count + 1}" : name.Trim()[..Math.Min(24, name.Trim().Length)],
                PeerId = peerId,
                Role = role,
                ReconnectToken = reconnectToken
            };

            // Spawn in front of the 8,064.5 m HQ docking bay, facing the station (-Z).
            int slot = Players.Count;
            var ship = SpawnShip(playerId, ShipDefinition.Fighter02.Id,
                new Vector3((slot - 4.5f) * 60f, 12f, 280f + (slot % 2) * 70f),
                "player_shared", isPlayer: true, isNpc: false, player.Name + " · " + ShipDefinition.Fighter02.DisplayName);
            player.ActiveShipId = ship.Id;
            Players[playerId] = player;
            _reconnectTokens[reconnectToken.ToString()] = playerId;
            _tokenExpiry[reconnectToken.ToString()] = DateTimeOffset.UtcNow + SessionTokenLifetime;
            _events.Add($"PlayerJoined:{player.Name}:{playerId}");
            return new JoinResponse(true, peerId, playerId.ToString(), "OK", Players.Count);
        }
    }

    public void DisconnectPeer(long peerId)
    {
        lock (_sync)
        {
            foreach (var player in Players.Values.Where(p => p.PeerId == peerId))
            {
                player.Connected = false;
                player.LastSeen = DateTimeOffset.UtcNow;
                _events.Add($"PlayerLeft:{player.Name}");
            }
            // Keep the player's ship parked so reconnecting with the stable token resumes control.
            var playerIds = Players.Values.Where(p => p.PeerId == peerId).Select(p => p.Id).ToHashSet();
            foreach (var ship in Ships.Values.Where(s => playerIds.Contains(s.OwnerId) && s.IsPlayerControlled))
                ship.WantsFire = false;
        }
    }

    public ShipState SpawnShip(EntityId ownerId, string definitionId, Vector3 position,
        string factionId, bool isPlayer, bool isNpc, string? name = null, AiBehavior aiBehavior = AiBehavior.Patrol)
    {
        var def = ShipDefinition.Catalog.TryGetValue(definitionId, out var d) ? d : ShipDefinition.Fighter;
        var ship = new ShipState
        {
            OwnerId = ownerId,
            DefinitionId = def.Id,
            Name = name ?? def.DisplayName,
            FactionId = factionId,
            IsPlayerControlled = isPlayer,
            IsNpc = isNpc,
            Position = position,
            Hull = def.HullMax,
            Shield = def.ShieldMax,
            Energy = def.EnergyMax
        };
        RegisterShip(ship, isNpc ? aiBehavior : null, position + new Vector3(120f, 0f, 80f));
        return ship;
    }

    public void RegisterShip(ShipState ship, AiBehavior? aiBehavior = null, Vector3? waypoint = null)
    {
        lock (_sync)
        {
            Ships[ship.Id] = ship;
            if (ship.IsNpc) Ai.Register(ship.Id, aiBehavior ?? AiBehavior.Patrol, waypoint ?? ship.Position);
        }
    }

    /// <summary>Returns the active ship of a player, or null if none.</summary>
    public ShipState? GetPlayerShip(EntityId playerId)
    {
        lock (_sync)
        {
            if (!Players.TryGetValue(playerId, out var player)) return null;
            return Ships.TryGetValue(player.ActiveShipId, out var ship) ? ship : null;
        }
    }

    /// <summary>Returns the owner player of a ship, or null if none.</summary>
    public PlayerState? GetShipOwner(EntityId shipId)
    {
        lock (_sync)
        {
            if (!Ships.TryGetValue(shipId, out var ship)) return null;
            return Players.TryGetValue(ship.OwnerId, out var player) ? player : null;
        }
    }

    public void SpawnInitialAi(int count = 2)
    {
        lock (_sync)
        {
            for (int i = 0; i < count; i++)
            {
                SpawnShip(EntityId.New(), ShipDefinition.Fighter.Id,
                    new Vector3(200f + i * 45f, 15f + i * 20f, 520f + i * 40f),
                    "ashen_syndicate", isPlayer: false, isNpc: true,
                    $"Asche-Raider-{i + 1}", i == 0 ? AiBehavior.Attack : AiBehavior.Patrol);
            }
        }
    }

    /// <summary>Validates and applies one fixed simulation step.</summary>
    public void Step(float dt, IReadOnlyDictionary<EntityId, PlayerCommand> commands)
    {
        lock (_sync)
        {
            if (WorldFrozen || dt <= 0f) return;
            dt = MathF.Min(dt, 0.1f);
            Tick++;
            WorldTime += dt;

            foreach (var (playerId, rawCommand) in commands)
            {
                if (!Players.TryGetValue(playerId, out var player) || !player.Connected) continue;
                if (!Ships.TryGetValue(player.ActiveShipId, out var ship) || !ship.Alive) continue;
                var command = rawCommand.Validate();
                if (_lastSequence.TryGetValue(playerId, out var prev))
                {
                    if (command.Sequence <= prev) continue;
                    if (command.Sequence - prev > 1000) continue;
                }
                _lastSequence[playerId] = command.Sequence;
                _lastCommands[playerId] = command;

                // Automatic landing when the ship enters HQ proximity: control passes to the station.
                Vector3 stationPos = new(Station.Position.X, Station.Position.Y, Station.Position.Z);
                if (!player.Docked && Vector3.Distance(ship.Position, stationPos) < 90f)
                {
                    player.Docked = true;
                    player.HqZone = HqZone.LandingBay;
                    player.AvatarPosition = stationPos + HqZones.Spawn(HqZone.LandingBay);
                    player.AvatarOrientation = Quaternion.Identity;
                    player.AvatarPitch = 0f;
                    Missions.AutoStart(MissionDefinition.FirstContact.Id, player.Id);
                    _events.Add($"AutoLanding:{player.Name}");
                    _events.Add($"PlayerDocked:{player.Name}:{HqZone.LandingBay}");
                }
                if (player.Docked)
                {
                    ship.Position = stationPos + new Vector3(0f, 2.5f, -35f);
                    ship.Velocity = Vector3.Zero;
                    ship.AngularVelocity = Vector3.Zero;
                    ship.WantsFire = false;
                }

                if (command.ToggleAvatar && player.HasAvatar)
                {
                    player.AvatarActive = !player.AvatarActive;
                    if (player.AvatarActive)
                    {
                        // Park the ship so avatar movement cannot be mistaken for ship flight.
                        ship.Velocity = Vector3.Zero;
                        ship.AngularVelocity = Vector3.Zero;
                        player.AvatarPosition = ship.Position + SpaceMath.Rotate(new Vector3(0f, 0.90f, 0f), ship.Orientation);
                    }
                    _events.Add($"AvatarToggled:{player.Name}:{player.AvatarActive}");
                }
                if (player.AvatarActive && player.HasAvatar)
                {
                    const float walkSpeed = 2.4f;
                    Vector3 localMove = new Vector3(command.Strafe.X, 0f, -command.Thrust) * walkSpeed * dt;
                    if (player.Docked)
                    {
                        // Avatar walks inside the current HQ zone, relative to its own facing.
                        Vector3 worldMove = SpaceMath.Rotate(localMove, player.AvatarOrientation);
                        player.AvatarPosition += worldMove;
                        var bounds = HqZones.Bounds(player.HqZone);
                        Vector3 rel = player.AvatarPosition - stationPos;
                        rel = new Vector3(
                            SpaceMath.Clamp(rel.X, bounds.MinX, bounds.MaxX),
                            0f,
                            SpaceMath.Clamp(rel.Z, bounds.MinZ, bounds.MaxZ));
                        player.AvatarPosition = stationPos + rel;
                        player.AvatarOrientation = SpaceMath.FromEulerDegrees(0f, -command.Rotation.Y * 90f * dt, 0f) * player.AvatarOrientation;
                        player.AvatarPitch = SpaceMath.Clamp(player.AvatarPitch + command.Rotation.X * 60f * dt, -60f, 60f);
                        // Park the docked ship on the landing bay deck.
                        ship.Position = stationPos + new Vector3(0f, 2.5f, -35f);
                        ship.Velocity = Vector3.Zero;
                        ship.AngularVelocity = Vector3.Zero;
                        ship.WantsFire = false;
                    }
                    else
                    {
                        // Avatar walks inside the ship hull.
                        Vector3 worldMove = SpaceMath.Rotate(localMove, ship.Orientation);
                        player.AvatarPosition += worldMove;
                        Vector3 rel = SpaceMath.RotateInverse(player.AvatarPosition - ship.Position, ship.Orientation);
                        rel = new Vector3(
                            SpaceMath.Clamp(rel.X, -0.95f, 0.95f),
                            0.90f,
                            SpaceMath.Clamp(rel.Z, -1.5f, 1.2f));
                        player.AvatarPosition = ship.Position + SpaceMath.Rotate(rel, ship.Orientation);
                        player.AvatarOrientation = ship.Orientation * SpaceMath.FromEulerDegrees(0f, -command.Rotation.Y * 90f * dt, 0f);
                        player.AvatarPitch = SpaceMath.Clamp(player.AvatarPitch + command.Rotation.X * 60f * dt, -60f, 60f);
                        ship.Velocity = Vector3.Zero;
                        ship.AngularVelocity = Vector3.Zero;
                        ship.WantsFire = false;
                    }
                }
                else if (!player.Docked)
                {
                    ship.WantsFire = command.Fire;
                    ship.TargetId = command.TargetId;
                    ShipPhysics.Integrate(ship, command, dt);
                }
            }

            // AI commands
            var aiCommands = new Dictionary<EntityId, PlayerCommand>();
            Vector3 dockingApproach = new(StationState.DockingApproachPoint.X, StationState.DockingApproachPoint.Y,
                StationState.DockingApproachPoint.Z);
            foreach (var ship in Ships.Values.Where(s => s.IsNpc && s.Alive))
                aiCommands[ship.Id] = Ai.ComputeCommand(ship, Ships, dockingApproach, dt);

            foreach (var (shipId, command) in aiCommands)
            {
                if (!Ships.TryGetValue(shipId, out var ship)) continue;
                ship.WantsFire = command.Fire;
                ship.TargetId = command.TargetId;
                ShipPhysics.Integrate(ship, command, dt);
            }

            foreach (var ship in Ships.Values.ToArray())
            {
                ShipPhysics.Regenerate(ship, dt);
                if (ship.WantsFire)
                    Combat.TryFire(ship, ship.TargetId, Ships);
                ship.WantsFire = false;
            }

            Combat.Update(dt, Ships, _events);

            // Respawn destroyed player ships at the docking approach so the player is never stuck.
            var deadPlayerShips = Ships.Values
                .Where(s => s.IsPlayerControlled && !s.Alive &&
                            Players.Values.Any(p => p.ActiveShipId == s.Id))
                .ToList();
            foreach (var dead in deadPlayerShips)
            {
                var player = Players.Values.FirstOrDefault(p => p.ActiveShipId == dead.Id);
                if (player is null || !player.Connected) continue;
                int idx = Players.Values.ToList().IndexOf(player);
                float x = (idx - (Players.Count - 1) / 2f) * 55f;
                var newShip = SpawnShip(player.Id, ShipDefinition.Fighter02.Id,
                    new Vector3(x, 12f, 280f),
                    "player_shared", isPlayer: true, isNpc: false,
                    player.Name + " · " + ShipDefinition.Fighter02.DisplayName);
                player.ActiveShipId = newShip.Id;
                Ships.Remove(dead.Id);
                _events.Add($"PlayerRespawned:{player.Name}:{newShip.Id}");
            }

            Economy.Tick(dt, _events);
            Missions.Tick(dt, _events);
            Diplomacy.TickAutonomous(dt, _events);
            FactionEconomy.Tick(dt, _events);
            _fleetSpawnTimer += dt;
            if (_fleetSpawnTimer >= 60f)
            {
                _fleetSpawnTimer = 0;
                foreach (var faction in FactionCatalog.Default.Where(f => f.Id != "player_shared"))
                {
                    float rel = Diplomacy.GetRelation(faction.Id, "player_shared");
                    if (rel < -50f && Fleets.GetFleetsByFaction(faction.Id).Count() < 2)
                    {
                        int count = faction.MilitaryStrength > 150 ? 4 : 2;
                        Fleets.SpawnFleet(faction.Id, faction.Name + "-Flotte",
                            new Vector3(400f + _random.Next(-200, 200), 30f, 700f + _random.Next(-150, 250)),
                            count, faction.Aggression, Ships,
                            sh => { Ships[sh.Id] = sh; if (sh.IsNpc) Ai.Register(sh.Id, AI.AiBehavior.Attack, sh.Position + new Vector3(100f, 0f, 80f)); });
                        _events.Add($"FleetSpawned:{faction.Id}");
                    }
                }
            }
            Fleets.Tick(dt, Ships, Diplomacy, dockingApproach, _events);

            // Station defense turrets engage nearby hostiles.
            if (Station.Modules.Any(m => m.Type == ModuleType.WeaponPlatform))
                FireStationDefense();

            TrimEvents();
        }
    }

    private void FireStationDefense()
    {
        // Defense turrets are mounted near the forward docking bay, not at the aft tip.
        Vector3 stationPos = new(Station.Position.X, Station.Position.Y,
            Station.Position.Z + StationState.DockingApproachPoint.Z);
        var hostile = Ships.Values.FirstOrDefault(s => s.Alive &&
            s.FactionId != "player_shared" &&
            SpaceMath.DistanceSquared(s.Position, stationPos) < 900f * 900f);
        if (hostile is null) return;

        Vector3 dir = SpaceMath.NormalizeOrZero(hostile.Position - stationPos);
        Combat.Projectiles.Add(new ProjectileState
        {
            OwnerId = HostPlayerId,
            WeaponType = WeaponType.PointDefense,
            Position = stationPos + dir * 25f,
            Direction = dir,
            Velocity = dir * 380f,
            Damage = 12f,
            ShieldMultiplier = 1.3f,
            Radius = 0.5f,
            Range = 950f,
            TargetId = hostile.Id
        });
    }

    public bool TryBuildModule(EntityId actor, ModuleType type, string operationId, out string reason)
    {
        lock (_sync) return Builder.TryBuild(actor, type, operationId, Tick, null, out reason);
    }

    public bool TryUpgradeModule(EntityId actor, Guid moduleId, string operationId, out string reason)
    {
        lock (_sync) return Builder.TryUpgrade(actor, moduleId, operationId, Tick, out reason);
    }

    /// <summary>Authoritative undock: release the ship from the landing bay into the approach zone.</summary>
    public bool TryUndockHq(EntityId actor, out string reason)
    {
        lock (_sync)
        {
            if (!Players.TryGetValue(actor, out var player) || !player.Connected)
            {
                reason = "Spieler nicht verbunden";
                return false;
            }
            if (!player.Docked)
            {
                reason = "Schiff ist nicht angedockt";
                return false;
            }
            if (!Ships.TryGetValue(player.ActiveShipId, out var ship) || !ship.Alive)
            {
                reason = "Kein aktives Schiff";
                return false;
            }
            Vector3 stationPos = new(Station.Position.X, Station.Position.Y, Station.Position.Z);
            player.Docked = false;
            player.AvatarActive = false;
            ship.Position = stationPos + new Vector3(0f, 12f, 130f);
            ship.Velocity = Vector3.Zero;
            ship.AngularVelocity = Vector3.Zero;
            ship.Orientation = Quaternion.Identity;
            _events.Add($"HqUndock:{player.Name}");
            reason = "OK";
            return true;
        }
    }

    /// <summary>Authoritative teleporter: move a docked player's avatar between HQ zones.</summary>
    public bool TryTeleportHqZone(EntityId actor, string zoneName, out string reason)
    {
        lock (_sync)
        {
            if (!Players.TryGetValue(actor, out var player) || !player.Connected)
            {
                reason = "Spieler nicht verbunden";
                return false;
            }
            if (!player.Docked)
            {
                reason = "Erst an der HQ-Landebucht andocken";
                return false;
            }
            if (!HqZones.TryParse(zoneName, out var zone))
            {
                reason = "Unbekannte HQ-Zone";
                return false;
            }
            Vector3 stationPos = new(Station.Position.X, Station.Position.Y, Station.Position.Z);
            player.HqZone = zone;
            player.AvatarPosition = stationPos + HqZones.Spawn(zone);
            player.AvatarOrientation = Quaternion.Identity;
            player.AvatarPitch = 0f;
            _events.Add($"HqTeleport:{player.Name}:{zone}");
            reason = "OK";
            return true;
        }
    }

    public bool TryStartMission(EntityId actor, string missionId, string operationId, out string reason)
    {
        lock (_sync) return Missions.TryStart(actor, missionId, operationId, Tick, out reason);
    }

    public void OnPlayerDestroyed(EntityId killerId, EntityId victimId)
    {
        lock (_sync)
        {
            if (Players.TryGetValue(killerId, out var killer)) killer.Kills++;
            Missions.Advance("meridian_skirmish", "eliminate");
            _events.Add($"Kill:{killerId}:{victimId}");
        }
    }

    public void Freeze()
    {
        lock (_sync)
        {
            WorldFrozen = true;
            _events.Add("WorldFrozen");
        }
    }

    public WorldSnapshot CreateSnapshot()
    {
        lock (_sync)
        {
            return new WorldSnapshot
            {
                Tick = Tick,
                WorldTime = WorldTime,
                SavedAt = DateTimeOffset.UtcNow,
                WorldFrozen = WorldFrozen,
                Station = Station,
                Resources = Resources.Clone(),
                Players = Players.Values.Select(p => new PlayerState
                {
                    Id = p.Id, Name = p.Name, PeerId = p.PeerId,
                    Role = Permissions.GetRole(p.Id) ?? p.Role,
                    ActiveShipId = p.ActiveShipId, Kills = p.Kills, Docked = p.Docked,
                    HqZone = p.HqZone,
                    MissionsCompleted = p.MissionsCompleted,
                    ReconnectToken = p.ReconnectToken, LastSeen = p.LastSeen,
                    Connected = p.Connected
                }).ToList(),
                Ships = Ships.Values.ToList(),
                Projectiles = [],
                Explosions = [],
                Technologies = new Dictionary<string, float>(Economy.Technologies),
                Relations = Diplomacy.Factions.Values.ToDictionary(f => f.Id, f => f.Relations.GetValueOrDefault("player_shared")),
                Missions = Missions.Active.Values.ToList(),
                CompletedMissions = Missions.Completed.ToList(),
                AuditLog = Permissions.AuditLog.ToList(),
                Events = _events.ToList(),
                CompletedOperations = Builder.CompletedOperations.ToList()
            };
        }
    }

    public void Restore(WorldSnapshot snapshot)
    {
        lock (_sync)
        {
            Tick = snapshot.Tick;
            WorldTime = snapshot.WorldTime;
            WorldFrozen = snapshot.WorldFrozen;

            Station.Modules.Clear();
            Station.Modules.AddRange(snapshot.Station.Modules);
            if (Station.Modules.Count == 0)
            {
                Station.Modules.Add(new StationModuleState { Type = ModuleType.CommandCenter });
                Station.Modules.Add(new StationModuleState { Type = ModuleType.Hangar, Position = new Vector3Like(18f, 0f, 0f) });
                Station.Modules.Add(new StationModuleState { Type = ModuleType.PowerPlant, Position = new Vector3Like(-18f, 0f, 0f) });
            }
            Station.RecalculateCapacity();
            Station.Hull = MathF.Min(Station.HullMax, snapshot.Station.Hull <= 0 ? Station.HullMax : snapshot.Station.Hull);
            Station.Shield = MathF.Min(Station.ShieldMax, snapshot.Station.Shield <= 0 ? Station.ShieldMax : snapshot.Station.Shield);

            Resources.Alloy = snapshot.Resources.Alloy;
            Resources.Crystal = snapshot.Resources.Crystal;
            Resources.Fuel = snapshot.Resources.Fuel;
            Resources.EnergyCells = snapshot.Resources.EnergyCells;
            Resources.ResearchData = snapshot.Resources.ResearchData;

            Players.Clear();
            foreach (var p in snapshot.Players)
            {
                // No network peers are connected right after a world load.
                p.Connected = false;
                p.PeerId = 0;
                Players[p.Id] = p;
                Permissions.SetRole(p.Id, p.Role);
                _reconnectTokens[p.ReconnectToken.ToString()] = p.Id;
                if (p.Role == Role.StationCommander) HostPlayerId = p.Id;
            }

            Ships.Clear();
            foreach (var s in snapshot.Ships) Ships[s.Id] = s;
            foreach (var s in Ships.Values.Where(s => s.IsNpc)) Ai.Register(s.Id, AiBehavior.Attack, s.Position);

            _events.Clear();
            _events.AddRange(snapshot.Events);

            Missions.Restore(snapshot.Missions, snapshot.CompletedMissions);
        }
    }

    public WorldDelta CreateDelta(int clientRevision)
    {
        lock (_sync)
        {
            return new WorldDelta(
                Tick, WorldTime, Resources.GetHashCode(),
                Ships.Values.Where(s => s.Version >= clientRevision).ToList(),
                [], Combat.Projectiles.ToList(), Combat.Explosions.ToList(), new List<string>(_events),
                Players.Values.Where(p => p.AvatarActive && p.HasAvatar)
                    .Select(p => new AvatarState(p.Id, p.AvatarPosition, p.AvatarOrientation, p.AvatarActive, p.HasAvatar, p.AvatarPitch)).ToList());
        }
    }

    private void TrimEvents()
    {
        if (_events.Count > 256) _events.RemoveRange(0, _events.Count - 256);
    }
}

