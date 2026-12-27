namespace SpaceFrontier.Factions;

public sealed class FactionState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string HomeSystem { get; set; } = "";
    public string Ideology { get; set; } = "";
    public float MilitaryStrength { get; set; }
    public float EconomicStrength { get; set; }
    public float Aggression { get; set; }
    public Dictionary<string, float> Relations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class FactionCatalog
{
    public static readonly IReadOnlyList<FactionState> Default =
    [
        new() { Id = "player_shared", Name = "Meridian-Konklave", HomeSystem = "Meridian", Ideology = "Kooperative Siedler", MilitaryStrength = 100, EconomicStrength = 100, Aggression = 0.1f },
        new() { Id = "khal_dominion", Name = "Khal-Dominion", HomeSystem = "Khar-System", Ideology = "Militärische Expansion", MilitaryStrength = 220, EconomicStrength = 130, Aggression = 0.75f },
        new() { Id = "velari_concord", Name = "Velari-Konkordat", HomeSystem = "Velar", Ideology = "Handel und Diplomatie", MilitaryStrength = 110, EconomicStrength = 240, Aggression = 0.15f },
        new() { Id = "ashen_syndicate", Name = "Asche-Syndikat", HomeSystem = "Cinder-Rift", Ideology = "Raubritter und Schmuggel", MilitaryStrength = 130, EconomicStrength = 90, Aggression = 0.9f },
        new() { Id = "solari_order", Name = "Solari-Orden", HomeSystem = "Helios", Ideology = "Forschung und Wächter", MilitaryStrength = 170, EconomicStrength = 150, Aggression = 0.3f }
    ];
}
