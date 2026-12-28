using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Ships;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class PlayerShipAssociationTests
{
    [Fact]
    public void PlayerShip_HasPlayerNameInShipName()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Kommandant", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId);

        Assert.NotNull(ship);
        Assert.Contains("Kommandant", ship!.Name);
        Assert.Equal(playerId, ship.OwnerId);
    }

    [Fact]
    public void GetShipOwner_ReturnsCorrectPlayer()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Pilot1", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId)!;

        var owner = world.GetShipOwner(ship.Id);
        Assert.NotNull(owner);
        Assert.Equal(playerId, owner!.Id);
        Assert.Equal("Pilot1", owner.Name);
    }

    [Fact]
    public void MultiplePlayers_HaveDistinctShips()
    {
        var world = new SimulationWorld();
        var p1 = EntityId.Parse(world.TryJoin(1, "Alpha", Guid.NewGuid()).PlayerId);
        var p2 = EntityId.Parse(world.TryJoin(2, "Beta", Guid.NewGuid()).PlayerId);

        var s1 = world.GetPlayerShip(p1)!;
        var s2 = world.GetPlayerShip(p2)!;

        Assert.NotEqual(s1.Id, s2.Id);
        Assert.Contains("Alpha", s1.Name);
        Assert.Contains("Beta", s2.Name);
        Assert.Equal(p1, s1.OwnerId);
        Assert.Equal(p2, s2.OwnerId);
    }

    [Fact]
    public void PlayerShip_UsesFighter02Definition()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Test", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId)!;

        Assert.Equal("fighter_02", ship.DefinitionId);
    }
}
