using System.Numerics;

namespace SpaceFrontier.Stations;

/// <summary>Interior zones of the shared HQ, all inside the non-rotating front section.</summary>
public enum HqZone { LandingBay = 0, MarketAtrium = 1, ControlCenter = 2 }

public static class HqZones
{
    public static readonly IReadOnlyList<HqZone> All =
        [HqZone.LandingBay, HqZone.MarketAtrium, HqZone.ControlCenter];

    public static string Title(HqZone zone) => zone switch
    {
        HqZone.LandingBay => "Landebucht",
        HqZone.MarketAtrium => "Markt / Atrium",
        HqZone.ControlCenter => "Kontrollzentrum",
        _ => "Unbekannt"
    };

    /// <summary>Avatar spawn point (feet on floor, Y = 0) for each zone.</summary>
    public static Vector3 Spawn(HqZone zone) => zone switch
    {
        HqZone.LandingBay => new Vector3(0f, 0f, 14f),
        HqZone.MarketAtrium => new Vector3(0f, 0f, -580f),
        HqZone.ControlCenter => new Vector3(0f, 0f, -1120f),
        _ => new Vector3(0f, 0f, 14f)
    };

    /// <summary>Teleporter pad position in each zone.</summary>
    public static Vector3 Teleporter(HqZone zone) => zone switch
    {
        HqZone.LandingBay => new Vector3(0f, 0f, 8f),
        HqZone.MarketAtrium => new Vector3(0f, 0f, -560f),
        HqZone.ControlCenter => new Vector3(0f, 0f, -1100f),
        _ => new Vector3(0f, 0f, 8f)
    };

    /// <summary>Walkable bounds (min/max X, min/max Z) for each zone.</summary>
    public static (float MinX, float MaxX, float MinZ, float MaxZ) Bounds(HqZone zone) => zone switch
    {
        HqZone.LandingBay => (-70f, 70f, -85f, 18f),
        HqZone.MarketAtrium => (-90f, 90f, -750f, -520f),
        HqZone.ControlCenter => (-80f, 80f, -1240f, -1050f),
        _ => (-70f, 70f, -85f, 18f)
    };

    public static bool TryParse(string? value, out HqZone zone) =>
        Enum.TryParse(value, true, out zone) && All.Contains(zone);
}
