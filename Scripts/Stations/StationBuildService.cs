using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Permissions;

namespace SpaceFrontier.Stations;

/// <summary>
/// Atomic, idempotent station build/upgrade transactions guarded by unique operation IDs.
/// </summary>
public sealed class StationBuildService
{
    private readonly StationState _station;
    private readonly ResourceSet _resources;
    private readonly PermissionService _permissions;
    private readonly HashSet<string> _completedOperations = new(StringComparer.Ordinal);
    private readonly object _sync = new();

    public StationBuildService(StationState station, ResourceSet resources, PermissionService permissions)
    {
        _station = station;
        _resources = resources;
        _permissions = permissions;
    }

    public IReadOnlyCollection<string> CompletedOperations
    {
        get { lock (_sync) return _completedOperations.ToArray(); }
    }

    public bool TryBuild(EntityId actor, ModuleType type, string operationId, long tick,
        Vector3Like? position, out string reason)
    {
        if (!_completedOperations.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt (Duplikat)";
            return false;
        }

        bool authorized = _permissions.TryAuthorize(actor, Permission.BuildModule, "BuildModule", type.ToString(), tick, out reason);
        if (!authorized) return false;

        if (!StationModules.Catalog.TryGetValue(type, out var def))
        {
            reason = "Unbekanntes Modul";
            return false;
        }

        if (_station.Modules.Count(m => m.Type == type) >= 12)
        {
            reason = "Modullimit erreicht";
            return false;
        }

        if (!_permissions.TryAuthorize(actor, Permission.SpendResources, "SpendResources", def.Id, tick, out reason))
            return false;

        if (!_resources.CanAfford(def.BuildCost))
        {
            reason = "Unzureichende Ressourcen";
            return false;
        }

        // From here on the operation is atomic in memory (single authoritative thread/tick).
        _resources.Deduct(def.BuildCost);
        _station.Modules.Add(new StationModuleState
        {
            Type = type,
            Position = position ?? new Vector3Like(
                (float)Math.Cos(_station.Modules.Count * 0.9) * 22f,
                0f,
                (float)Math.Sin(_station.Modules.Count * 0.9) * 22f)
        });
        _station.RecalculateCapacity();
        if (_station.PowerUsed > _station.PowerCapacity)
        {
            // Rollback if power budget would be violated.
            _station.Modules.RemoveAt(_station.Modules.Count - 1);
            _resources.Add(def.BuildCost);
            _station.RecalculateCapacity();
            reason = "Energiekapazität unzureichend – zuerst Energieversorgung ausbauen";
            return false;
        }
        reason = "OK";
        return true;
    }

    public bool TryUpgrade(EntityId actor, Guid moduleId, string operationId, long tick, out string reason)
    {
        if (!_completedOperations.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt (Duplikat)";
            return false;
        }
        if (!_permissions.TryAuthorize(actor, Permission.BuildModule, "UpgradeModule", moduleId.ToString(), tick, out reason))
            return false;

        var module = _station.Modules.FirstOrDefault(m => m.Id == moduleId);
        if (module is null)
        {
            reason = "Modul nicht gefunden";
            return false;
        }
        var def = StationModules.Catalog[module.Type];
        if (module.Level >= def.MaxLevel)
        {
            reason = "Maximale Upgrade-Stufe erreicht";
            return false;
        }
        var cost = ScaleCost(def.BuildCost, 0.75f * module.Level);
        if (!_permissions.TryAuthorize(actor, Permission.SpendResources, "SpendResources", def.Id, tick, out reason))
            return false;
        if (!_resources.CanAfford(cost))
        {
            reason = "Unzureichende Ressourcen";
            return false;
        }

        _resources.Deduct(cost);
        module.Level++;
        _station.RecalculateCapacity();
        if (_station.PowerUsed > _station.PowerCapacity)
        {
            module.Level--;
            _resources.Add(cost);
            _station.RecalculateCapacity();
            reason = "Energiekapazität unzureichend";
            return false;
        }
        reason = "OK";
        return true;
    }

    public static ResourceSet ScaleCost(ResourceSet baseCost, float factor) => new()
    {
        Alloy = (int)MathF.Round(baseCost.Alloy * factor),
        Crystal = (int)MathF.Round(baseCost.Crystal * factor),
        Fuel = (int)MathF.Round(baseCost.Fuel * factor),
        EnergyCells = (int)MathF.Round(baseCost.EnergyCells * factor),
        ResearchData = (int)MathF.Round(baseCost.ResearchData * factor)
    };
}
