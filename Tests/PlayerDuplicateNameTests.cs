using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class PlayerDuplicateNameTests
{
    [Fact]
    public void DuplicateConnectedName_IsRejected()
    {
        var world = new SimulationWorld();
        var join1 = world.TryJoin(1, "Dieter", Guid.NewGuid());
        Assert.True(join1.Accepted);

        // Same name, different token, while first is still connected → rejected
        var join2 = world.TryJoin(2, "Dieter", Guid.NewGuid());
        Assert.False(join2.Accepted);
        Assert.Contains("bereits vergeben", join2.Reason);
    }

    [Fact]
    public void DisconnectedPlayer_CanBeReclaimed()
    {
        var world = new SimulationWorld();
        var token1 = Guid.NewGuid();
        var join1 = world.TryJoin(1, "Dieter", token1);
        Assert.True(join1.Accepted);
        var playerId = EntityId.Parse(join1.PlayerId);

        world.DisconnectPeer(1);
        Assert.False(world.Players[playerId].Connected);

        // Reclaim with new token
        var token2 = Guid.NewGuid();
        var join2 = world.TryJoin(2, "Dieter", token2);
        Assert.True(join2.Accepted);
        Assert.Equal(playerId, EntityId.Parse(join2.PlayerId));
        Assert.True(world.Players[playerId].Connected);
        Assert.Equal(2, world.Players[playerId].PeerId);
    }

    [Fact]
    public void Reset_ClearsAllState()
    {
        var world = new SimulationWorld();
        world.TryJoin(1, "Player1", Guid.NewGuid());
        world.TryJoin(2, "Player2", Guid.NewGuid());
        world.TryBuildModule(EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId), SpaceFrontier.Stations.ModuleType.Storage, "reset-op", out _);

        world.Reset();

        Assert.Empty(world.Players);
        Assert.Empty(world.Ships);
        Assert.Equal(0, world.Tick);
        Assert.False(world.WorldFrozen);
    }

    [Fact]
    public void PlayerName_IsAssociatedWithShip()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Dieter", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId);

        Assert.NotNull(ship);
        Assert.Contains("Dieter", ship!.Name);
        Assert.Equal(playerId, ship.OwnerId);
    }
}
