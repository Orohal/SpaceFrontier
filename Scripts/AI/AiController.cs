using System.Numerics;
using SpaceFrontier.Combat;
using SpaceFrontier.Core;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Ships;

namespace SpaceFrontier.AI;

public enum AiBehavior
{
    Patrol,
    Attack,
    Evade,
    Escort,
    Formation,
    Defend,
    Retreat,
    Trade
}

/// <summary>Host-only AI. Produces the same PlayerCommand type as human clients.</summary>
public sealed class AiController
{
    private readonly Dictionary<EntityId, AiBehavior> _behaviors = [];
    private readonly Dictionary<EntityId, Vector3> _waypoints = [];
    private readonly Random _random = new(4321);

    public void Register(EntityId shipId, AiBehavior behavior = AiBehavior.Patrol, Vector3? waypoint = null)
    {
        _behaviors[shipId] = behavior;
        if (waypoint is not null) _waypoints[shipId] = waypoint.Value;
    }

    public void SetBehavior(EntityId shipId, AiBehavior behavior) => _behaviors[shipId] = behavior;
    public AiBehavior GetBehavior(EntityId shipId) => _behaviors.GetValueOrDefault(shipId, AiBehavior.Patrol);

    public PlayerCommand ComputeCommand(ShipState ship, IReadOnlyDictionary<EntityId, ShipState> ships,
        Vector3 stationPosition, float dt)
    {
        var cmd = PlayerCommand.Empty;
        var behavior = GetBehavior(ship.Id);
        var def = ship.GetDefinition();

        EntityId? nearestEnemy = null;
        float bestDistSq = float.MaxValue;
        foreach (var other in ships.Values)
        {
            if (!other.Alive || other.Id == ship.Id || other.FactionId == ship.FactionId) continue;
            float d = SpaceMath.DistanceSquared(ship.Position, other.Position);
            if (d < bestDistSq) { bestDistSq = d; nearestEnemy = other.Id; }
        }

        // stationPosition is the HQ docking approach point (+Z in front of the 8 km station).
        Vector3 goal = stationPosition + new Vector3(120f, 15f, 80f);
        if (_waypoints.TryGetValue(ship.Id, out var wp)) goal = wp;
        if (behavior == AiBehavior.Retreat) goal = stationPosition + new Vector3(0f, 80f, 350f);

        if (nearestEnemy is not null && behavior is AiBehavior.Attack or AiBehavior.Defend or AiBehavior.Escort or AiBehavior.Patrol)
        {
            var enemy = ships[nearestEnemy.Value];
            float dist = MathF.Sqrt(bestDistSq);
            Vector3 toEnemy = enemy.Position - ship.Position;
            Vector3 desiredForward = SpaceMath.NormalizeOrZero(toEnemy);
            Vector3 localForward = SpaceMath.RotateInverse(desiredForward, ship.Orientation);

            cmd.Rotation = new Vector3(
                SpaceMath.Clamp(localForward.Y * 3f, -1f, 1f),
                SpaceMath.Clamp(-localForward.X * 3f, -1f, 1f),
                0f);

            if (dist > def.PrimaryWeapon.Range * 0.55f)
                cmd.Thrust = 1f;
            else if (dist < def.Radius * 14f)
                cmd.Thrust = -0.6f;
            else
                cmd.Strafe = new Vector3((float)Math.Sin(ship.Position.X * 0.05f), 0f, 0f);

            cmd.Boost = behavior == AiBehavior.Attack && dist > 250f;
            cmd.Fire = behavior != AiBehavior.Patrol || dist < 260f;
            cmd.TargetId = nearestEnemy;

            if (ship.Hull < def.HullMax * 0.25f && behavior != AiBehavior.Defend)
                _behaviors[ship.Id] = AiBehavior.Retreat;
        }
        else
        {
            Vector3 toGoal = goal - ship.Position;
            float dist = toGoal.Length();
            if (dist < 30f)
            {
                _waypoints[ship.Id] = goal + new Vector3(
                    (float)(_random.NextDouble() - 0.5) * 280f,
                    (float)(_random.NextDouble() - 0.5) * 90f,
                    (float)(_random.NextDouble() - 0.5) * 280f);
            }
            Vector3 localDir = SpaceMath.RotateInverse(SpaceMath.NormalizeOrZero(toGoal), ship.Orientation);
            cmd.Rotation = new Vector3(
                SpaceMath.Clamp(localDir.Y * 2.5f, -1f, 1f),
                SpaceMath.Clamp(-localDir.X * 2.5f, -1f, 1f),
                SpaceMath.Clamp(-localDir.Z * 0.5f, -0.3f, 0.3f));
            cmd.Thrust = dist > 45f ? 0.8f : 0f;
            cmd.Fire = behavior == AiBehavior.Defend;
        }

        if (behavior == AiBehavior.Trade && Vector3.Distance(ship.Position, stationPosition) < 140f)
            cmd.Thrust = 0f;

        return cmd;
    }
}
