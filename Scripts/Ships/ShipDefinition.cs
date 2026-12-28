using SpaceFrontier.Combat;

namespace SpaceFrontier.Ships;

/// <summary>Data-driven ship template; loaded from Data/ships/*.json or defined in code.</summary>
public sealed record ShipDefinition(
    string Id,
    ShipClass Class,
    string DisplayName,
    float Radius,
    float Mass,
    float Thrust,
    float BoostMultiplier,
    float StrafeThrust,
    float PitchRate,
    float YawRate,
    float RollRate,
    float LinearDamping,
    float AngularDamping,
    float MaxSpeed,
    float HullMax,
    float ShieldMax,
    float ShieldRegen,
    float EnergyMax,
    float EnergyRegen,
    WeaponDefinition PrimaryWeapon,
    string ModelPath,
    int BuildCostAlloy,
    int BuildCostCrystal,
    float BuildSeconds)
{
    public static ShipDefinition Fighter { get; } = new(
        "vanguard_fighter", ShipClass.Fighter, "Vanguard-Jäger",
        2.4f, 45f, 95f, 1.75f, 52f,
        1.9f, 1.7f, 2.2f, 0.35f, 2.8f, 140f,
        90f, 55f, 6f, 100f, 14f,
        WeaponDefinition.LaserPulse, "res://Scenes/Ships/Fighter.tscn",
        120, 15, 8f);

    public static ShipDefinition Interceptor { get; } = new(
        "spectre_interceptor", ShipClass.Interceptor, "Spectre-Abfangjäger",
        2.0f, 32f, 145f, 2.0f, 78f,
        2.5f, 2.2f, 2.9f, 0.32f, 3.4f, 190f,
        75f, 45f, 7f, 110f, 16f,
        WeaponDefinition.LaserPulse, "res://Scenes/Ships/Fighter.tscn",
        160, 25, 10f);

    public static ShipDefinition Corvette { get; } = new(
        "sentinel_corvette", ShipClass.Corvette, "Sentinel-Korvette",
        5.5f, 260f, 55f, 1.4f, 28f,
        0.9f, 0.85f, 1.1f, 0.4f, 1.9f, 75f,
        420f, 210f, 9f, 220f, 18f,
        WeaponDefinition.PlasmaCannon, "res://Scenes/Ships/Corvette.tscn",
        480, 90, 25f);

    public static ShipDefinition Frigate { get; } = new(
        "bastion_frigate", ShipClass.Frigate, "Bastion-Fregatte",
        9f, 900f, 32f, 1.3f, 16f,
        0.55f, 0.5f, 0.7f, 0.45f, 1.4f, 48f,
        1100f, 520f, 12f, 400f, 24f,
        WeaponDefinition.PlasmaCannon, "res://Scenes/Ships/Corvette.tscn",
        1100, 210, 45f);

    public static ShipDefinition Destroyer { get; } = new(
        "lance_destroyer", ShipClass.Destroyer, "Lance-Zerstörer",
        14f, 2400f, 22f, 1.25f, 11f,
        0.4f, 0.36f, 0.5f, 0.5f, 1.2f, 34f,
        2400f, 1100f, 16f, 700f, 30f,
        WeaponDefinition.MissileBattery, "res://Scenes/Ships/Destroyer.tscn",
        2400, 480, 80f);

    public static ShipDefinition Cruiser { get; } = new(
        "aegis_cruiser", ShipClass.Cruiser, "Aegis-Kreuzer",
        22f, 6500f, 14f, 1.2f, 7f,
        0.28f, 0.25f, 0.35f, 0.55f, 1.0f, 24f,
        5200f, 2400f, 22f, 1200f, 40f,
        WeaponDefinition.TorpedoLauncher, "res://Scenes/Ships/Destroyer.tscn",
        5200, 950, 150f);

    public static ShipDefinition Battleship { get; } = new(
        "sovereign_battleship", ShipClass.Battleship, "Sovereign-Schlachtschiff",
        36f, 18000f, 8f, 1.15f, 4f,
        0.18f, 0.16f, 0.22f, 0.6f, 0.8f, 16f,
        12000f, 5600f, 30f, 2400f, 55f,
        WeaponDefinition.TorpedoLauncher, "res://Scenes/Ships/Destroyer.tscn",
        12000, 2400, 300f);

    public static ShipDefinition Carrier { get; } = new(
        "horizon_carrier", ShipClass.Carrier, "Horizon-Trägerschiff",
        45f, 26000f, 6f, 1.1f, 3f,
        0.14f, 0.12f, 0.18f, 0.65f, 0.7f, 12f,
        9500f, 4800f, 26f, 2600f, 50f,
        WeaponDefinition.PointDefense, "res://Scenes/Ships/Destroyer.tscn",
        14000, 2800, 360f);

    public static ShipDefinition SupplyShip { get; } = new(
        "harvest_supply", ShipClass.SupplyShip, "Harvest-Versorgungsschiff",
        10f, 1100f, 26f, 1.3f, 13f,
        0.45f, 0.42f, 0.55f, 0.45f, 1.5f, 42f,
        650f, 260f, 8f, 300f, 20f,
        WeaponDefinition.PointDefense, "res://Scenes/Ships/Corvette.tscn",
        850, 140, 40f);

    public static ShipDefinition ResearchShip { get; } = new(
        "oracle_research", ShipClass.ResearchShip, "Oracle-Forschungsschiff",
        8f, 720f, 30f, 1.3f, 15f,
        0.5f, 0.46f, 0.6f, 0.44f, 1.6f, 46f,
        480f, 320f, 10f, 380f, 26f,
        WeaponDefinition.PointDefense, "res://Scenes/Ships/Corvette.tscn",
        950, 260, 45f);

    public static ShipDefinition Transporter { get; } = new(
        "meridian_transporter", ShipClass.Transporter, "Meridian-Transporter",
        12f, 1600f, 24f, 1.3f, 12f,
        0.4f, 0.36f, 0.48f, 0.5f, 1.3f, 38f,
        780f, 340f, 9f, 340f, 22f,
        WeaponDefinition.PointDefense, "res://Scenes/Ships/Corvette.tscn",
        1050, 180, 50f);

    public static ShipDefinition Bomber { get; } = new(
        "eclipse_bomber", ShipClass.Bomber, "Eclipse-Bomber",
        3.6f, 95f, 78f, 1.5f, 42f,
        1.4f, 1.3f, 1.7f, 0.38f, 2.3f, 110f,
        140f, 80f, 5f, 140f, 12f,
        WeaponDefinition.MissileBattery, "res://Scenes/Ships/Fighter.tscn",
        240, 45, 14f);

    public static ShipDefinition Fighter02 { get; } = new(
        "fighter_02", ShipClass.Fighter, "Fighter-02",
        2.5f, 50f, 100f, 1.8f, 55f,
        2.0f, 1.8f, 2.3f, 0.33f, 2.9f, 150f,
        95f, 60f, 6f, 105f, 15f,
        WeaponDefinition.LaserPulse, "res://Scenes/Ships/Fighter_02.tscn",
        130, 20, 9f);

    public static IReadOnlyDictionary<string, ShipDefinition> Catalog { get; } =
        new Dictionary<string, ShipDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [Fighter.Id] = Fighter,
            [Interceptor.Id] = Interceptor,
            [Bomber.Id] = Bomber,
            [Corvette.Id] = Corvette,
            [Frigate.Id] = Frigate,
            [Destroyer.Id] = Destroyer,
            [Cruiser.Id] = Cruiser,
            [Battleship.Id] = Battleship,
            [Carrier.Id] = Carrier,
            [SupplyShip.Id] = SupplyShip,
            [ResearchShip.Id] = ResearchShip,
            [Transporter.Id] = Transporter,
            [Fighter02.Id] = Fighter02,
        };
}
