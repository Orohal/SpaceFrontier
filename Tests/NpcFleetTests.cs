using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Factions;
using SpaceFrontier.Ships;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class NpcFleetTests
{
    [Fact]
    public void SpawnFleet_CreatesShipsAndRegistersThem()
    {
        var world = new SimulationWorld();
        var registered = new List<ShipState>();
        var fleet = world.Fleets.SpawnFleet("ashen_syndicate", "Asche-Raider-Gruppe",
            new System.Numerics.Vector3(200f, 0f, -100f), 3, 0.8f,
            world.Ships, s => { world.Ships[s.Id] = s; registered.Add(s); });

        Assert.Equal(3, fleet.ShipIds.Count);
        Assert.Equal("ashen_syndicate", fleet.FactionId);
        Assert.Equal(FleetOrder.Patrol, fleet.Order);
        Assert.True(fleet.Alive);
        Assert.Equal(3, registered.Count);
        Assert.All(registered, s => Assert.Equal("ashen_syndicate", s.FactionId));
    }

    [Fact]
    public void FleetTick_UpdatesOrderBasedOnDiplomacy()
    {
        var world = new SimulationWorld();
        var fleet = world.Fleets.SpawnFleet("khal_dominion", "Khal-Flotte",
            new System.Numerics.Vector3(300f, 0f, 0f), 2, 0.7f,
            world.Ships, s => world.Ships[s.Id] = s);

        // Set hostile relation
        world.Diplomacy.AdjustRelation("khal_dominion", "player_shared", -60f);

        var events = new List<string>();
        world.Fleets.Tick(1f, world.Ships, world.Diplomacy, new System.Numerics.Vector3(0f, 0f, 0f), events);

        Assert.Equal(FleetOrder.Attack, fleet.Order);
        Assert.Contains(events, e => e.StartsWith("FleetOrder:") && e.Contains("Attack"));
    }

    [Fact]
    public void FleetMorale_DropsAndTriggersRetreat()
    {
        var world = new SimulationWorld();
        var fleet = world.Fleets.SpawnFleet("ashen_syndicate", "Raider",
            new System.Numerics.Vector3(100f, 0f, 0f), 4, 0.9f,
            world.Ships, s => world.Ships[s.Id] = s);

        // Destroy 3 of 4 ships
        var ships = fleet.ShipIds.Take(3).ToList();
        foreach (var id in ships)
            world.Ships[id].Hull = 0f;

        world.Diplomacy.AdjustRelation("ashen_syndicate", "player_shared", -80f);
        fleet.Order = FleetOrder.Attack;
        fleet.Morale = 0.2f;

        var events = new List<string>();
        world.Fleets.Tick(1f, world.Ships, world.Diplomacy, new System.Numerics.Vector3(0f, 0f, 0f), events);

        Assert.Equal(FleetOrder.Retreat, fleet.Order);
        Assert.Contains(events, e => e.Contains("Retreat"));
    }

    [Fact]
    public void DestroyedFleet_IsRemovedAndEventFired()
    {
        var world = new SimulationWorld();
        var fleet = world.Fleets.SpawnFleet("ashen_syndicate", "Doomed",
            new System.Numerics.Vector3(50f, 0f, 0f), 2, 0.5f,
            world.Ships, s => world.Ships[s.Id] = s);

        foreach (var id in fleet.ShipIds.ToList())
            world.Ships[id].Hull = 0f;

        var events = new List<string>();
        world.Fleets.Tick(1f, world.Ships, world.Diplomacy, new System.Numerics.Vector3(0f, 0f, 0f), events);

        Assert.False(world.Fleets.Fleets.ContainsKey(fleet.Id));
        Assert.Contains(events, e => e.StartsWith("FleetDestroyed:"));
    }

    [Fact]
    public void FleetTick_MovesShipsTowardFormation()
    {
        var world = new SimulationWorld();
        var fleet = world.Fleets.SpawnFleet("ashen_syndicate", "Mover",
            new System.Numerics.Vector3(200f, 0f, 0f), 2, 0.5f,
            world.Ships, s => world.Ships[s.Id] = s);

        var ship = world.Ships[fleet.ShipIds[0]];
        var startPos = ship.Position;
        Assert.True(world.Ships.ContainsKey(fleet.ShipIds[0]), "Ship should be in world");

        fleet.Order = FleetOrder.Patrol;
        fleet.PatrolOrigin = new System.Numerics.Vector3(500f, 0f, 0f);
        fleet.FormationCenter = new System.Numerics.Vector3(500f, 0f, 0f);

        var events = new List<string>();
        for (int i = 0; i < 50; i++)
            world.Fleets.Tick(0.1f, world.Ships, world.Diplomacy, new System.Numerics.Vector3(0f, 0f, 0f), events);

        Assert.True(ship.Position.X > startPos.X, "Schiff sollte sich zur Formation bewegen start=" + startPos.X + " end=" + ship.Position.X + " vel=" + ship.Velocity.X);
    }
}


