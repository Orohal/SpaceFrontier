using SpaceFrontier.Economy;

namespace SpaceFrontier.Stations;

public enum ModuleType
{
    CommandCenter,
    Hangar,
    Shipyard,
    Habitat,
    PowerPlant,
    ResearchCenter,
    Storage,
    Refinery,
    TradeCenter,
    WeaponPlatform,
    ShieldGenerator
}

public sealed record StationModuleDefinition(
    ModuleType Type,
    string Id,
    string DisplayName,
    ResourceSet BuildCost,
    float EnergyOutput,
    float EnergyDemand,
    ResourceSet ProductionPerMinute,
    int MaxLevel,
    int HullBonus,
    int ShieldBonus);

public static class StationModules
{
    public static readonly IReadOnlyDictionary<ModuleType, StationModuleDefinition> Catalog =
        new Dictionary<ModuleType, StationModuleDefinition>
        {
            [ModuleType.CommandCenter] = Make(ModuleType.CommandCenter, "command", "Kommandozentrale",
                new ResourceSet { Alloy = 600, Crystal = 80 }, 20f, 0f, new(), 3, 400, 100),
            [ModuleType.Hangar] = Make(ModuleType.Hangar, "hangar", "Hangar",
                new ResourceSet { Alloy = 320, Crystal = 40 }, 0f, 12f, new(), 4, 180, 40),
            [ModuleType.Shipyard] = Make(ModuleType.Shipyard, "shipyard", "Werft",
                new ResourceSet { Alloy = 850, Crystal = 160 }, 0f, 28f, new(), 3, 260, 60),
            [ModuleType.Habitat] = Make(ModuleType.Habitat, "habitat", "Wohnbereich",
                new ResourceSet { Alloy = 260, Crystal = 30 }, 0f, 6f, new(), 3, 120, 20),
            [ModuleType.PowerPlant] = Make(ModuleType.PowerPlant, "power", "Energieversorgung",
                new ResourceSet { Alloy = 380, Crystal = 90, Fuel = 100 }, 75f, 0f,
                new ResourceSet { EnergyCells = 40 }, 4, 140, 30),
            [ModuleType.ResearchCenter] = Make(ModuleType.ResearchCenter, "research", "Forschungszentrum",
                new ResourceSet { Alloy = 480, Crystal = 140 }, 0f, 18f,
                new ResourceSet { ResearchData = 15 }, 3, 150, 40),
            [ModuleType.Storage] = Make(ModuleType.Storage, "storage", "Lager",
                new ResourceSet { Alloy = 220 }, 0f, 3f, new(), 4, 100, 20),
            [ModuleType.Refinery] = Make(ModuleType.Refinery, "refinery", "Raffinerie",
                new ResourceSet { Alloy = 420, Crystal = 50 }, 0f, 16f,
                new ResourceSet { Alloy = 60, Fuel = 25 }, 3, 160, 30),
            [ModuleType.TradeCenter] = Make(ModuleType.TradeCenter, "trade", "Handelszentrum",
                new ResourceSet { Alloy = 500, Crystal = 70 }, 0f, 10f,
                new ResourceSet { Crystal = 5 }, 3, 140, 40),
            [ModuleType.WeaponPlatform] = Make(ModuleType.WeaponPlatform, "turret", "Waffenplattform",
                new ResourceSet { Alloy = 560, Crystal = 110 }, 0f, 22f, new(), 3, 220, 40),
            [ModuleType.ShieldGenerator] = Make(ModuleType.ShieldGenerator, "shield", "Schildgenerator",
                new ResourceSet { Alloy = 620, Crystal = 180 }, 0f, 30f, new(), 3, 200, 350)
        };

    private static StationModuleDefinition Make(ModuleType type, string id, string name, ResourceSet cost,
        float output, float demand, ResourceSet production, int maxLevel, int hull, int shield) =>
        new(type, id, name, cost, output, demand, production, maxLevel, hull, shield);
}

public sealed class StationModuleState
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public ModuleType Type { get; init; }
    public int Level { get; set; } = 1;
    public Vector3Like Position { get; set; }
    public float BuildProgress { get; set; } = 1f;
}

/// <summary>Godot-free serializable 3D vector for persistence/network snapshots.</summary>
public readonly record struct Vector3Like(float X, float Y, float Z);
