namespace SpaceFrontier.Combat;

public enum WeaponType
{
    Laser,
    Plasma,
    Missile,
    Torpedo,
    PointDefense
}

public sealed record WeaponDefinition(
    WeaponType Type,
    string Name,
    float Damage,
    float ShieldMultiplier,
    float Speed,
    float Range,
    float Cooldown,
    float EnergyCost,
    float Radius,
    bool Homing)
{
    public static WeaponDefinition LaserPulse { get; } = new(
        WeaponType.Laser, "Laser-Puls", 9f, 1.25f, 320f, 900f, 0.28f, 4f, 0.35f, false);

    public static WeaponDefinition PlasmaCannon { get; } = new(
        WeaponType.Plasma, "Plasmageschütz", 24f, 1.1f, 180f, 1100f, 0.85f, 14f, 0.9f, false);

    public static WeaponDefinition MissileBattery { get; } = new(
        WeaponType.Missile, "Raketensalve", 38f, 0.85f, 120f, 1600f, 1.5f, 22f, 1.1f, true);

    public static WeaponDefinition TorpedoLauncher { get; } = new(
        WeaponType.Torpedo, "Torpedo", 85f, 0.75f, 95f, 2200f, 2.6f, 45f, 1.8f, true);

    public static WeaponDefinition PointDefense { get; } = new(
        WeaponType.PointDefense, "Punktverteidigung", 7f, 1.4f, 420f, 650f, 0.22f, 3f, 0.25f, true);
}
