using SpaceFrontier.Core;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Economy;

/// <summary>Shared production, mining, repair, research and ship construction.</summary>
public sealed class EconomyService
{
    private readonly ResourceSet _resources;
    private readonly StationState _station;
    private readonly PermissionService _permissions;
    private readonly Dictionary<string, float> _technologies = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _operations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _fractional = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, float> Technologies => _technologies;

    public EconomyService(ResourceSet resources, StationState station, PermissionService permissions)
    {
        _resources = resources;
        _station = station;
        _permissions = permissions;
    }

    public void Tick(float dt, List<string> events)
    {
        float minutes = dt / 60f;
        float powerRatio = _station.PowerUsed <= _station.PowerCapacity ? 1f
            : _station.PowerCapacity / MathF.Max(0.01f, _station.PowerUsed);

        foreach (var module in _station.Modules)
        {
            if (!StationModules.Catalog.TryGetValue(module.Type, out var def)) continue;
            var prod = def.ProductionPerMinute;
            if (prod.Alloy == 0 && prod.Crystal == 0 && prod.Fuel == 0 && prod.EnergyCells == 0 && prod.ResearchData == 0)
                continue;
            AddFractional("alloy", prod.Alloy * module.Level * minutes * powerRatio);
            AddFractional("crystal", prod.Crystal * module.Level * minutes * powerRatio);
            AddFractional("fuel", prod.Fuel * module.Level * minutes * powerRatio);
            AddFractional("energycells", prod.EnergyCells * module.Level * minutes * powerRatio);
            AddFractional("researchdata", prod.ResearchData * module.Level * minutes * powerRatio);
        }
        // Passive asteroid mining by the shared station.
        AddFractional("alloy", 2.5f * dt * powerRatio);
        AddFractional("fuel", 0.8f * dt * powerRatio);
        _ = events;
    }

    private void AddFractional(string resource, float delta)
    {
        if (delta <= 0f) return;
        float acc = _fractional.GetValueOrDefault(resource) + delta;
        int whole = (int)acc;
        _fractional[resource] = acc - whole;
        if (whole > 0) _resources[resource] += whole;
    }

    public bool TryDeposit(EntityId actor, ResourceSet amount, long tick, out string reason)
    {
        if (!_permissions.TryAuthorize(actor, Permission.DepositResources, "DepositResources", "station", tick, out reason))
            return false;
        if (amount.Alloy < 0 || amount.Crystal < 0 || amount.Fuel < 0 || amount.EnergyCells < 0 || amount.ResearchData < 0)
        {
            reason = "Ungültige Ressourcenmenge";
            return false;
        }
        _resources.Add(amount);
        reason = "OK";
        return true;
    }

    public bool TryTrade(EntityId actor, string sellResource, string buyResource, int amount, long tick, out string reason)
    {
        if (!_permissions.TryAuthorize(actor, Permission.Trade, "Trade", $"{sellResource}->{buyResource}", tick, out reason))
            return false;
        if (amount <= 0 || amount > 10000 || sellResource == buyResource)
        {
            reason = "Ungültiger Handel";
            return false;
        }
        int rate = (sellResource.ToLowerInvariant(), buyResource.ToLowerInvariant()) switch
        {
            ("alloy", "crystal") => 8,
            ("crystal", "alloy") => 5,
            ("fuel", "alloy") => 3,
            ("alloy", "fuel") => 2,
            _ => 0
        };
        if (rate == 0 || _resources[sellResource] < amount)
        {
            reason = "Unzureichende Ressourcen oder keine Handelsroute";
            return false;
        }
        _resources[sellResource] -= amount;
        _resources[buyResource] += amount * rate;
        reason = "OK";
        return true;
    }

    public bool TryResearch(EntityId actor, string techId, string operationId, long tick, out string reason)
    {
        if (!_operations.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt";
            return false;
        }
        if (!_permissions.TryAuthorize(actor, Permission.Research, "Research", techId, tick, out reason))
            return false;
        if (_technologies.ContainsKey(techId))
        {
            reason = "Technologie bereits erforscht";
            return false;
        }
        int cost = techId switch
        {
            "shield_efficiency" => 150,
            "weapon_overcharge" => 220,
            "drive_optimization" => 180,
            _ => 200
        };
        if (_resources.ResearchData < cost)
        {
            reason = "Unzureichende Forschungsdaten";
            return false;
        }
        _resources.ResearchData -= cost;
        _technologies[techId] = 1f;
        reason = "OK";
        return true;
    }

    public ShipState? TryBuildShip(EntityId actor, string definitionId, EntityId ownerId, string operationId,
        long tick, out string reason)
    {
        if (!_operations.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt";
            return null;
        }
        if (!_permissions.TryAuthorize(actor, Permission.BuildShip, "BuildShip", definitionId, tick, out reason))
            return null;
        if (!ShipDefinition.Catalog.TryGetValue(definitionId, out var def))
        {
            reason = "Unbekannte Schiffsklasse";
            return null;
        }
        if (!_station.Modules.Any(m => m.Type == ModuleType.Shipyard))
        {
            reason = "Werft erforderlich";
            return null;
        }
        var cost = new ResourceSet { Alloy = def.BuildCostAlloy, Crystal = def.BuildCostCrystal };
        if (!_permissions.TryAuthorize(actor, Permission.SpendResources, "SpendResources", definitionId, tick, out reason))
            return null;
        if (!_resources.CanAfford(cost))
        {
            reason = "Unzureichende Ressourcen";
            return null;
        }
        _resources.Deduct(cost);
        reason = "OK";
        return new ShipState
        {
            OwnerId = ownerId,
            DefinitionId = def.Id,
            Name = def.DisplayName,
            Hull = def.HullMax,
            Shield = def.ShieldMax,
            Energy = def.EnergyMax,
            Position = new System.Numerics.Vector3(35f, 0f, 35f)
        };
    }

    public bool TryRepair(EntityId actor, ShipState ship, string operationId, long tick, out string reason)
    {
        if (!_operations.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt";
            return false;
        }
        if (!_permissions.TryAuthorize(actor, Permission.RepairShip, "RepairShip", ship.Id.ToString(), tick, out reason))
            return false;
        var def = ship.GetDefinition();
        if (ship.Hull >= def.HullMax && ship.Shield >= def.ShieldMax)
        {
            reason = "Schiff ist unbeschädigt";
            return false;
        }
        var cost = new ResourceSet { Alloy = 20 };
        if (!_resources.CanAfford(cost))
        {
            reason = "Unzureichende Ressourcen";
            return false;
        }
        _resources.Deduct(cost);
        ship.Hull = def.HullMax;
        ship.Shield = def.ShieldMax;
        foreach (var key in ship.Subsystems.Keys.ToList()) ship.Subsystems[key] = 0f;
        reason = "OK";
        return true;
    }
}
