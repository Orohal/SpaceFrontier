using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Networking.Protocol;

namespace SpaceFrontier.Ships;

/// <summary>
/// Deterministic 6-DOF inertial flight integration. Shared by host simulation and client prediction.
/// </summary>
public static class ShipPhysics
{
    public const float MaxDelta = 0.1f;

    public static void Integrate(ShipState ship, PlayerCommand command, float dt, ShipDefinition? def = null)
    {
        def ??= ship.GetDefinition();
        dt = MathF.Min(dt, MaxDelta);
        if (dt <= 0f || !ship.Alive) return;

        float engineHealth = 1f - ship.Subsystems.GetValueOrDefault("engines", 0f);
        float boost = command.Boost ? def.BoostMultiplier : 1f;
        float thrustFactor = MathF.Max(0.15f, engineHealth) * boost;

        Vector3 localThrust = new(
            command.Strafe.X * def.StrafeThrust,
            command.Strafe.Y * def.StrafeThrust,
            -command.Thrust * def.Thrust * thrustFactor);

        // Cap input magnitude so diagonal thrust is not faster than forward thrust.
        if (localThrust.Length() > def.Thrust * thrustFactor)
            localThrust = SpaceMath.NormalizeOrZero(localThrust) * (def.Thrust * thrustFactor);

        Vector3 worldAccel = SpaceMath.Rotate(localThrust, ship.Orientation) / def.Mass;
        ship.Velocity += worldAccel * dt;

        // Exponential damping produces inertia without unbounded speed.
        float damping = MathF.Exp(-def.LinearDamping * dt);
        ship.Velocity *= damping;
        if (ship.Velocity.Length() > def.MaxSpeed * boost)
            ship.Velocity = SpaceMath.NormalizeOrZero(ship.Velocity) * (def.MaxSpeed * boost);

        Vector3 localAngular = new(
            command.Rotation.X * def.PitchRate,
            -command.Rotation.Y * def.YawRate,
            -command.Rotation.Z * def.RollRate);

        float angularFactor = MathF.Max(0.2f, engineHealth);
        ship.AngularVelocity += (localAngular * angularFactor - ship.AngularVelocity) * MathF.Min(1f, def.AngularDamping * dt);
        ship.Orientation = SpaceMath.IntegrateAngularVelocity(ship.Orientation, ship.AngularVelocity, dt);
        ship.Position += ship.Velocity * dt;
        ship.Version++;
    }

    public static void Regenerate(ShipState ship, float dt)
    {
        if (!ship.Alive) return;
        var def = ship.GetDefinition();
        float shieldHealth = 1f - ship.Subsystems.GetValueOrDefault("shields", 0f);
        ship.Shield = MathF.Min(def.ShieldMax, ship.Shield + def.ShieldRegen * shieldHealth * dt);
        ship.Energy = MathF.Min(def.EnergyMax, ship.Energy + def.EnergyRegen * dt);
        ship.WeaponCooldown = MathF.Max(0f, ship.WeaponCooldown - dt);
    }
}
