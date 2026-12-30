using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class StationAndEconomyTests
{
    [Fact]
    public void BuildModule_ChecksPermissionDeductsOnceAndLogsAudit()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var crewToken = Guid.NewGuid();
        var crew = EntityId.Parse(world.TryJoin(2, "Crew", crewToken).PlayerId);

        int alloyBefore = world.Resources.Alloy;
        int moduleCountBefore = world.Station.Modules.Count;
        var cost = StationModules.Catalog[ModuleType.Storage].BuildCost;

        // Crew is not allowed to build.
        Assert.False(world.TryBuildModule(crew, ModuleType.Storage, "op-crew-1", out string reason));
        Assert.Contains("Berechtigung", reason);
        Assert.Equal(alloyBefore, world.Resources.Alloy);

        // Commander builds once, duplicate operation ID is rejected without double charge.
        Assert.True(world.TryBuildModule(host, ModuleType.Storage, "op-host-1", out reason));
        Assert.Equal(alloyBefore - cost.Alloy, world.Resources.Alloy);
        Assert.Equal(moduleCountBefore + 1, world.Station.Modules.Count);
        Assert.False(world.TryBuildModule(host, ModuleType.Storage, "op-host-1", out reason));
        Assert.Contains("Duplikat", reason);
        Assert.Equal(alloyBefore - cost.Alloy, world.Resources.Alloy);
        Assert.Equal(moduleCountBefore + 1, world.Station.Modules.Count);

        var audit = world.Permissions.AuditLog;
        // Denied build: 1 audit entry. Successful build: BuildModule + SpendResources = 2. Duplicate short-circuits (idempotent, no side effects).
        Assert.Equal(3, audit.Count);
        Assert.False(audit[0].Allowed);
        Assert.True(audit[1].Allowed);
        Assert.True(audit[2].Allowed);
    }

    [Fact]
    public void RoleCanBeConfiguredWithIndividualGrantAndDenial()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var crew = EntityId.Parse(world.TryJoin(2, "Crew", Guid.NewGuid()).PlayerId);

        Assert.False(world.Permissions.Has(crew, Permission.BuildModule, out _));
        world.Permissions.Grant(crew, Permission.BuildModule);
        Assert.True(world.Permissions.Has(crew, Permission.BuildModule, out var why));
        Assert.Equal("individuell gewährt", why);
        world.Permissions.Deny(crew, Permission.BuildModule);
        Assert.False(world.Permissions.Has(crew, Permission.BuildModule, out why));
        Assert.Equal("explizit verweigert", why);

        int before = world.Resources.Alloy;
        Assert.True(world.TryBuildModule(host, ModuleType.Storage, "grant-op", out _));
        Assert.True(world.Resources.Alloy < before);
    }

    [Fact]
    public void PowerBudget_PreventsModuleThatExceedsCapacity()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        world.Resources.Alloy = 100_000;
        world.Resources.Crystal = 100_000;
        world.Resources.Fuel = 100_000;

        // Build many high-demand modules until the power budget blocks further construction.
        bool blocked = false;
        for (int i = 0; i < 25; i++)
        {
            if (!world.TryBuildModule(host, ModuleType.ShieldGenerator, $"shield-op-{i}", out var reason))
            {
                Assert.Contains("Energie", $"Modul {i} abgelehnt: {reason}");
                blocked = true;
                break;
            }
        }
        Assert.True(blocked);
        Assert.False(world.Station.PowerUsed > world.Station.PowerCapacity + 0.001f);
    }

    [Fact]
    public void Economy_ProductionTradeResearchAndShipbuildingWork()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        world.Resources.Alloy = 5000;
        world.Resources.Crystal = 1000;
        world.Resources.ResearchData = 500;

        int alloyStart = world.Resources.Alloy;
        for (int i = 0; i < 20; i++) world.Step(SimulationWorld.FixedTickSeconds, new Dictionary<EntityId, PlayerCommand>());
        Assert.True(world.Resources.Alloy > alloyStart, $"Passiver Abbau/Produktion muss Legierung erzeugen (start={alloyStart}, after={world.Resources.Alloy}, power={world.Station.PowerCapacity}/{world.Station.PowerUsed})");

        int crystalBefore = world.Resources.Crystal;
        Assert.True(world.Economy.TryTrade(host, "alloy", "crystal", 100, world.Tick, out _));
        Assert.Equal(crystalBefore + 800, world.Resources.Crystal);

        Assert.True(world.Economy.TryResearch(host, "shield_efficiency", "res-1", world.Tick, out _));
        Assert.True(world.Economy.Technologies.ContainsKey("shield_efficiency"));
        Assert.False(world.Economy.TryResearch(host, "shield_efficiency", "res-2", world.Tick, out _));

        Assert.Null(world.Economy.TryBuildShip(host, ShipDefinition.Fighter.Id, host, "ship-no-yard", world.Tick, out var why));
        Assert.Contains("Werft", why);
        Assert.True(world.TryBuildModule(host, ModuleType.Shipyard, "yard-op", out _));
        var ship = world.Economy.TryBuildShip(host, ShipDefinition.Fighter.Id, host, "ship-1", world.Tick, out why);
        Assert.True(ship is not null, $"Schiffsbau fehlgeschlagen: {why} | R={world.Resources.Alloy}/{world.Resources.Crystal}/{world.Resources.Fuel}/{world.Resources.EnergyCells}/{world.Resources.ResearchData} | Cost={ShipDefinition.Fighter.BuildCostAlloy}/{ShipDefinition.Fighter.BuildCostCrystal}");
        world.RegisterShip(ship);
        Assert.True(world.Ships.ContainsKey(ship.Id));
        Assert.Null(world.Economy.TryBuildShip(host, ShipDefinition.Fighter.Id, host, "ship-1", world.Tick, out why));
    }

    [Fact]
    public void Missions_StartAndCompleteFirstContactWithReward()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        int researchBefore = world.Resources.ResearchData;
        Assert.True(world.TryStartMission(host, "first_contact", "mission-1", out _));
        for (int i = 0; i < 120; i++) world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>());
        Assert.Contains("first_contact", world.Missions.Completed);
        Assert.True(world.Resources.ResearchData > researchBefore);
    }
}
