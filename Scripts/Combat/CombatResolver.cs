using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Combat;

/// <summary>Authoritative weapon firing, projectile integration, hit detection and subsystem damage.</summary>
public sealed class CombatResolver
{
    public List<ProjectileState> Projectiles { get; } = [];
    public List<ExplosionState> Explosions { get; } = [];
    private readonly Random _random = new(1337);

    public ProjectileState? TryFire(ShipState ship, EntityId? targetId, IReadOnlyDictionary<EntityId, ShipState> ships)
    {
        if (!ship.Alive || ship.WeaponCooldown > 0f) return null;
        var def = ship.GetDefinition();
        var weapon = def.PrimaryWeapon;
        float weaponsHealth = 1f - ship.Subsystems.GetValueOrDefault("weapons", 0f);
        if (weaponsHealth <= 0.05f || ship.Energy < weapon.EnergyCost) return null;

        Vector3 forward = SpaceMath.Rotate(SpaceMath.Forward, ship.Orientation);
        EntityId? lockedTarget = targetId;
        if (lockedTarget is not null && (!ships.TryGetValue(lockedTarget.Value, out var target) || !target.Alive || target.Id == ship.Id))
            lockedTarget = null;

        // Server-side assisted aim for NPC/homing weapons only within a narrow cone.
        Vector3 direction = forward;
        if (lockedTarget is not null && (weapon.Homing || ship.IsNpc))
        {
            Vector3 toTarget = ships[lockedTarget.Value].Position - ship.Position;
            if (toTarget.LengthSquared() > 0.01f)
            {
                Vector3 aimed = SpaceMath.NormalizeOrZero(toTarget);
                if (Vector3.Dot(aimed, forward) > 0.85f) direction = aimed;
            }
        }

        ship.Energy -= weapon.EnergyCost;
        ship.WeaponCooldown = weapon.Cooldown / MathF.Max(0.25f, weaponsHealth);

        float muzzleOffset = def.Radius + weapon.Radius + 0.4f;
        var projectile = new ProjectileState
        {
            OwnerId = ship.Id,
            WeaponType = weapon.Type,
            Position = ship.Position + forward * muzzleOffset,
            Direction = direction,
            Velocity = ship.Velocity + direction * weapon.Speed,
            Damage = weapon.Damage * MathF.Max(0.3f, weaponsHealth),
            ShieldMultiplier = weapon.ShieldMultiplier,
            Radius = weapon.Radius,
            Range = weapon.Range,
            TargetId = weapon.Homing ? lockedTarget : null
        };
        Projectiles.Add(projectile);
        return projectile;
    }

    public void Update(float dt, IReadOnlyDictionary<EntityId, ShipState> ships, List<string> events)
    {
        dt = MathF.Min(dt, 0.1f);
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            var p = Projectiles[i];
            p.Lifetime += dt;

            if (p.WeaponType is WeaponType.Missile or WeaponType.Torpedo or WeaponType.PointDefense
                && p.TargetId is not null && ships.TryGetValue(p.TargetId.Value, out var target) && target.Alive)
            {
                Vector3 desired = SpaceMath.NormalizeOrZero(target.Position - p.Position);
                float turnRate = p.WeaponType == WeaponType.PointDefense ? 4.5f : 2.2f;
                p.Direction = SpaceMath.NormalizeOrZero(Vector3.Lerp(p.Direction, desired, MathF.Min(1f, turnRate * dt)));
                p.Velocity = p.Direction * p.Velocity.Length();
            }

            Vector3 step = p.Velocity * dt;
            p.DistanceTraveled += step.Length();
            p.Position += step;

            if (p.DistanceTraveled >= p.Range || p.Lifetime > 12f)
            {
                p.Alive = false;
                Projectiles.RemoveAt(i);
                continue;
            }

            Vector3 segmentStart = p.Position - step;
            Vector3 segmentEnd = p.Position;
            foreach (var ship in ships.Values)
            {
                if (!ship.Alive || ship.Id == p.OwnerId) continue;
                float hitRadius = ship.GetDefinition().Radius + p.Radius;
                if (!SegmentIntersectsSphere(segmentStart, segmentEnd, ship.Position, hitRadius)) continue;

                ApplyDamage(ship, p.Damage, p.ShieldMultiplier, p.WeaponType, events);
                p.Alive = false;
                Projectiles.RemoveAt(i);
                break;
            }
        }

        for (int i = Explosions.Count - 1; i >= 0; i--)
        {
            var ex = Explosions[i];
            ex.TimeLeft -= dt;
            if (ex.TimeLeft <= 0f) Explosions.RemoveAt(i);
        }
    }

    /// <summary>Swept collision test prevents fast projectiles from tunneling through ships between ticks.</summary>
    public static bool SegmentIntersectsSphere(Vector3 a, Vector3 b, Vector3 center, float radius)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        float t = lenSq > 1e-8f ? SpaceMath.Clamp(Vector3.Dot(center - a, ab) / lenSq, 0f, 1f) : 0f;
        Vector3 closest = a + ab * t;
        return SpaceMath.DistanceSquared(closest, center) <= radius * radius;
    }

    public void ApplyDamage(ShipState ship, float damage, float shieldMultiplier, WeaponType type, List<string> events)
    {
        if (!ship.Alive) return;
        float shieldDamage = damage * shieldMultiplier;
        float absorbed = MathF.Min(ship.Shield, shieldDamage);
        ship.Shield -= absorbed;
        float remaining = damage - absorbed / MathF.Max(0.01f, shieldMultiplier);

        if (remaining > 0f)
        {
            ship.Hull = MathF.Max(0f, ship.Hull - remaining);
            ApplySubsystemDamage(ship, remaining, type);
        }

        if (!ship.Alive)
        {
            var def = ship.GetDefinition();
            Explosions.Add(new ExplosionState(EntityId.New(), ship.Position, def.Radius * 3.2f, def.HullMax, 1.2f));
            events.Add($"ShipDestroyed:{ship.Id}:{ship.Name}");
            ship.WantsFire = false;
        }
    }

    private void ApplySubsystemDamage(ShipState ship, float hullDamage, WeaponType type)
    {
        float ratio = hullDamage / MathF.Max(1f, ship.GetDefinition().HullMax);
        if (ratio < 0.01f) return;
        string subsystem = type switch
        {
            WeaponType.Laser or WeaponType.Plasma => "weapons",
            WeaponType.Missile or WeaponType.Torpedo => "engines",
            _ => "sensors"
        };
        ship.Subsystems[subsystem] = MathF.Min(1f, ship.Subsystems.GetValueOrDefault(subsystem) + ratio * (0.8f + (float)_random.NextDouble() * 0.6f));
        if (_random.NextDouble() < 0.25)
            ship.Subsystems["shields"] = MathF.Min(1f, ship.Subsystems.GetValueOrDefault("shields") + ratio * 0.5f);
    }
}
