using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Factions;

public sealed class NpcFleet
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FactionId { get; init; } = "";
    public string Name { get; init; } = "";
    public List<EntityId> ShipIds { get; } = [];
    public Vector3 FormationCenter { get; set; }
    public float FormationRadius { get; set; } = 80f;
    public FleetOrder Order { get; set; } = FleetOrder.Patrol;
    public EntityId? TargetShipId { get; set; }
    public Vector3 PatrolOrigin { get; set; }
    public float PatrolRadius { get; set; } = 500f;
    public float Aggression { get; set; } = 0.5f;
    public float Morale { get; set; } = 1f;
    public bool Alive => ShipIds.Count > 0;
}

public enum FleetOrder { Patrol, Attack, Defend, Escort, Retreat, Hold }

public sealed class NpcFleetManager
{
    private readonly Dictionary<Guid, NpcFleet> _fleets = new();
    private readonly Dictionary<string, List<Guid>> _factionFleets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _random = new(7777);
    private float _spawnTimer;

    public IReadOnlyDictionary<Guid, NpcFleet> Fleets => _fleets;

    public NpcFleet SpawnFleet(string factionId, string name, Vector3 origin, int shipCount,
        float aggression, IReadOnlyDictionary<EntityId, ShipState> ships, Action<ShipState> registerShip)
    {
        var fleet = new NpcFleet
        {
            FactionId = factionId, Name = name, PatrolOrigin = origin,
            FormationCenter = origin, Aggression = aggression
        };
        for (int i = 0; i < shipCount; i++)
        {
            float angle = (float)(i * 2 * Math.PI / Math.Max(1, shipCount));
            float r = fleet.FormationRadius * 0.5f;
            var pos = origin + new Vector3(MathF.Cos(angle) * r, (i % 2) * 15f, MathF.Sin(angle) * r);
            var ship = new ShipState
            {
                OwnerId = EntityId.New(), DefinitionId = ShipDefinition.Fighter.Id,
                Name = $"{name}-{i + 1}", FactionId = factionId, IsNpc = true,
                Position = pos, Hull = ShipDefinition.Fighter.HullMax,
                Shield = ShipDefinition.Fighter.ShieldMax, Energy = ShipDefinition.Fighter.EnergyMax
            };
            registerShip(ship);
            fleet.ShipIds.Add(ship.Id);
        }
        _fleets[fleet.Id] = fleet;
        if (!_factionFleets.TryGetValue(factionId, out var list))
            _factionFleets[factionId] = list = [];
        list.Add(fleet.Id);
        return fleet;
    }

    public void Tick(float dt, IReadOnlyDictionary<EntityId, ShipState> ships,
        DiplomacyService diplomacy, Vector3 stationPosition, List<string> events)
    {
        _spawnTimer += dt;
        if (_spawnTimer >= 120f)
        {
            _spawnTimer = 0;
            foreach (var faction in diplomacy.Factions.Values.Where(f => f.Id != "player_shared"))
            {
                float rel = diplomacy.GetRelation(faction.Id, "player_shared");
                if (rel < -30f && _random.NextDouble() < 0.4)
                    events.Add($"FleetSpawn:{faction.Id}:Reinforcement");
            }
        }
        foreach (var fleet in _fleets.Values.ToArray())
        {
            fleet.ShipIds.RemoveAll(id => !ships.TryGetValue(id, out var s) || !s.Alive);
            if (fleet.ShipIds.Count == 0)
            {
                _fleets.Remove(fleet.Id);
                _factionFleets.GetValueOrDefault(fleet.FactionId)?.Remove(fleet.Id);
                events.Add($"FleetDestroyed:{fleet.Id}:{fleet.Name}");
                continue;
            }
            float aliveRatio = (float)fleet.ShipIds.Count / MathF.Max(1f, fleet.ShipIds.Count + 1);
            fleet.Morale = MathF.Max(0.1f, fleet.Morale * 0.99f + aliveRatio * 0.01f);
            float relation = diplomacy.GetRelation(fleet.FactionId, "player_shared");
            if (relation < -40f && fleet.Order != FleetOrder.Attack && fleet.Morale > 0.3f)
            {
                fleet.Order = FleetOrder.Attack;
                fleet.TargetShipId = FindNearestPlayerShip(fleet, ships);
                events.Add($"FleetOrder:{fleet.Id}:Attack");
            }
            else if (relation > 20f && fleet.Order == FleetOrder.Attack)
            {
                fleet.Order = FleetOrder.Patrol;
                events.Add($"FleetOrder:{fleet.Id}:StandDown");
            }
            else if (fleet.Morale < 0.25f && fleet.Order == FleetOrder.Attack)
            {
                fleet.Order = FleetOrder.Retreat;
                events.Add($"FleetOrder:{fleet.Id}:Retreat");
            }
            switch (fleet.Order)
            {
                case FleetOrder.Patrol:
                    float t = (float)(DateTimeOffset.UtcNow.Ticks % 100000) / 100000f;
                    fleet.FormationCenter = fleet.PatrolOrigin + new Vector3(
                        MathF.Cos(t * MathF.Tau) * fleet.PatrolRadius * 0.3f, 0f,
                        MathF.Sin(t * MathF.Tau) * fleet.PatrolRadius * 0.3f);
                    break;
                case FleetOrder.Attack:
                    if (fleet.TargetShipId is not null && ships.TryGetValue(fleet.TargetShipId.Value, out var target) && target.Alive)
                        fleet.FormationCenter = target.Position;
                    else fleet.FormationCenter = stationPosition;
                    break;
                case FleetOrder.Retreat:
                    fleet.FormationCenter = fleet.PatrolOrigin;
                    break;
                case FleetOrder.Defend:
                    fleet.FormationCenter = stationPosition + new Vector3(200f, 0f, 0f);
                    break;
            }

            // Move individual ships toward formation positions.
            int idx2 = 0;
            foreach (var shipId in fleet.ShipIds)
            {
                if (!ships.TryGetValue(shipId, out var ship) || !ship.Alive) continue;
                float angle = (float)(idx2 * 2 * Math.PI / Math.Max(1, fleet.ShipIds.Count));
                float r = fleet.FormationRadius;
                var targetPos = fleet.FormationCenter + new Vector3(
                    MathF.Cos(angle) * r * 0.5f, 0f, MathF.Sin(angle) * r * 0.5f);
                var toTarget = targetPos - ship.Position;
                float dist = toTarget.Length();
                if (dist > 5f)
                {
                    var dir = toTarget / dist;
                    ship.Velocity = Vector3.Lerp(ship.Velocity, dir * 30f, 0.1f);
                    ship.Position += ship.Velocity * dt;
                }
                idx2++;
            }
        }
    }

    private EntityId? FindNearestPlayerShip(NpcFleet fleet, IReadOnlyDictionary<EntityId, ShipState> ships)
    {
        EntityId? best = null;
        float bestDist = float.MaxValue;
        foreach (var ship in ships.Values)
        {
            if (!ship.Alive || ship.FactionId == fleet.FactionId) continue;
            float d = (ship.Position - fleet.FormationCenter).LengthSquared();
            if (d < bestDist) { bestDist = d; best = ship.Id; }
        }
        return best;
    }

    public IEnumerable<NpcFleet> GetFleetsByFaction(string factionId) =>
        _factionFleets.TryGetValue(factionId, out var list)
            ? list.Select(id => _fleets.TryGetValue(id, out var f) ? f : null).Where(f => f is not null).Select(f => f!)
            : Enumerable.Empty<NpcFleet>();

    public void RemoveFleet(Guid fleetId)
    {
        if (_fleets.Remove(fleetId, out var fleet))
            _factionFleets.GetValueOrDefault(fleet.FactionId)?.Remove(fleetId);
    }
}

