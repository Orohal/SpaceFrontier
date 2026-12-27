using SpaceFrontier.Core;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Gameplay;

public sealed record StarSystem(string Id, string Name, Vector3Like Position, string[] Planets, string[] JumpPoints);
public sealed record Planet(string Id, string Name, float Radius, string Type);
public sealed record TradeRoute(string FromSystem, string ToSystem, string Resource);

/// <summary>Deterministic starting galaxy; extended by persistence and NPC factions.</summary>
public static class UniverseData
{
    public static readonly IReadOnlyList<StarSystem> Systems =
    [
        new("meridian", "Meridian-System", new(0f, 0f, 0f),
            ["Meridian Prime", "Cinder Moon", "Halo Belt"], ["velar_jump", "khar_jump"]),
        new("velar", "Velar", new(1800f, 120f, -900f),
            ["Velar IV", "Aurelia"], ["meridian_jump", "helios_jump"]),
        new("khar", "Khar-System", new(-1500f, -80f, 1200f),
            ["Khar Prime", "Ashen Rift"], ["meridian_jump", "cinder_jump"]),
        new("helios", "Helios", new(2600f, 400f, 800f),
            ["Helios II", "Solari Reach"], ["velar_jump"]),
        new("cinder", "Cinder-Rift", new(-2400f, 200f, 2100f),
            ["Cinder Rock", "Soot Belt"], ["khar_jump"])
    ];

    public static readonly IReadOnlyList<TradeRoute> Routes =
    [
        new("meridian", "velar", "crystal"),
        new("velar", "helios", "researchdata"),
        new("meridian", "khar", "alloy"),
        new("khar", "cinder", "fuel")
    ];
}
