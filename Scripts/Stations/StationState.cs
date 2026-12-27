namespace SpaceFrontier.Stations;

/// <summary>One shared station for all players of a world.</summary>
public sealed class StationState
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "Station Meridian";
    public string FactionId { get; set; } = "player_shared";
    public Vector3Like Position { get; set; } = new(0f, 0f, 0f);
    public float HullMax { get; set; } = 1000f;
    public float Hull { get; set; } = 1000f;
    public float ShieldMax { get; set; } = 400f;
    public float Shield { get; set; } = 400f;
    public float PowerCapacity { get; set; } = 20f;
    public float PowerUsed { get; set; }
    public List<StationModuleState> Modules { get; set; } = [];

    public void RecalculateCapacity()
    {
        float hull = 500f, shield = 100f, power = 0f, used = 0f;
        foreach (var module in Modules)
        {
            if (!StationModules.Catalog.TryGetValue(module.Type, out var def)) continue;
            float factor = module.Level;
            hull += def.HullBonus * factor;
            shield += def.ShieldBonus * factor;
            power += def.EnergyOutput * factor;
            used += def.EnergyDemand * factor;
        }
        HullMax = hull;
        ShieldMax = shield;
        PowerCapacity = power;
        PowerUsed = used;
        Hull = MathF.Min(Hull, HullMax);
        Shield = MathF.Min(Shield, ShieldMax);
    }
}
