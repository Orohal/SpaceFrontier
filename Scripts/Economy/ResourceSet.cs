namespace SpaceFrontier.Economy;

/// <summary>Shared station stockpile. All mutations happen on the authoritative host under transaction.</summary>
public sealed class ResourceSet
{
    // Zero by default so constructing a cost/amount object never implies hidden resource requirements.
    public int Alloy { get; set; }
    public int Crystal { get; set; }
    public int Fuel { get; set; }
    public int EnergyCells { get; set; }
    public int ResearchData { get; set; }

    public int this[string name]
    {
        get => name.ToLowerInvariant() switch
        {
            "alloy" => Alloy,
            "crystal" => Crystal,
            "fuel" => Fuel,
            "energycells" => EnergyCells,
            "researchdata" => ResearchData,
            _ => 0
        };
        set
        {
            switch (name.ToLowerInvariant())
            {
                case "alloy": Alloy = Math.Max(0, value); break;
                case "crystal": Crystal = Math.Max(0, value); break;
                case "fuel": Fuel = Math.Max(0, value); break;
                case "energycells": EnergyCells = Math.Max(0, value); break;
                case "researchdata": ResearchData = Math.Max(0, value); break;
                default: throw new ArgumentException($"Unknown resource: {name}", nameof(name));
            }
        }
    }

    public override string ToString() =>
        $"Leg.{Alloy} Krist.{Crystal} Treib.{Fuel} Energie.{EnergyCells} Forsch.{ResearchData}";

    public bool CanAfford(ResourceSet cost) =>
        Alloy >= cost.Alloy && Crystal >= cost.Crystal && Fuel >= cost.Fuel &&
        EnergyCells >= cost.EnergyCells && ResearchData >= cost.ResearchData;

    public void Deduct(ResourceSet cost)
    {
        if (!CanAfford(cost)) throw new InvalidOperationException("Insufficient shared resources.");
        Alloy -= cost.Alloy;
        Crystal -= cost.Crystal;
        Fuel -= cost.Fuel;
        EnergyCells -= cost.EnergyCells;
        ResearchData -= cost.ResearchData;
    }

    public void Add(ResourceSet amount)
    {
        Alloy += amount.Alloy;
        Crystal += amount.Crystal;
        Fuel += amount.Fuel;
        EnergyCells += amount.EnergyCells;
        ResearchData += amount.ResearchData;
    }

    public ResourceSet Clone() => new()
    {
        Alloy = Alloy, Crystal = Crystal, Fuel = Fuel,
        EnergyCells = EnergyCells, ResearchData = ResearchData
    };
}
