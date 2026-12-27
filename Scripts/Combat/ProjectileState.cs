using System.Numerics;
using SpaceFrontier.Core;

namespace SpaceFrontier.Combat;

public sealed class ProjectileState
{
    public EntityId Id { get; init; } = EntityId.New();
    public EntityId OwnerId { get; init; }
    public WeaponType WeaponType { get; init; }
    public Vector3 Position { get; set; }
    public Vector3 Velocity { get; set; }
    public Vector3 Direction { get; set; }
    public float Damage { get; init; }
    public float ShieldMultiplier { get; init; }
    public float Radius { get; init; }
    public float Range { get; init; }
    public float DistanceTraveled { get; set; }
    public float Lifetime { get; set; }
    public EntityId? TargetId { get; set; }
    public bool Alive { get; set; } = true;
}

public sealed class ExplosionState
{
    public EntityId Id { get; init; } = EntityId.New();
    public Vector3 Position { get; init; }
    public float Radius { get; init; }
    public float Strength { get; init; }
    public float TimeLeft { get; set; }

    public ExplosionState(EntityId id, Vector3 position, float radius, float strength, float timeLeft)
    {
        Id = id; Position = position; Radius = radius; Strength = strength; TimeLeft = timeLeft;
    }
}
