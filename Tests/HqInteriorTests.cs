using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class HqInteriorTests
{
    [Fact]
    public void FighterFitsHqLandingBayAndDockingCollar()
    {
        // Ship visual scale is Clamp(def.Radius / 2.4f, 0.85f, 7f).
        float scale = SpaceMath.Clamp(ShipDefinition.Fighter02.Radius / 2.4f, 0.85f, 7f);
        float shipRadius = ShipDefinition.Fighter02.Radius * scale;
        // Docking collar inner radius = 95 m; landing bay is 160 m wide, 30 m tall, 90 m deep.
        Assert.True(shipRadius * 10f < 95f, "Jager muss durch die Andockoeffnung passen");
        Assert.True(shipRadius * 4f < 30f, "Jager muss unter die Hangardecke passen");
        Assert.True(HqZones.Bounds(HqZone.LandingBay).MaxX - HqZones.Bounds(HqZone.LandingBay).MinX > 100f);
    }

    [Fact]
    public void DockedPlayer_CanTeleportBetweenAllHqZones()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Host", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId)!;

        // Bring ship to the docking approach and enter avatar mode.
        ship.Position = new Vector3(0f, 2.5f, 10f);
        ship.Velocity = Vector3.Zero;
        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true }
        });
        Assert.True(world.Players[playerId].Docked);
        Assert.Equal(HqZone.LandingBay, world.Players[playerId].HqZone);

        foreach (var zone in HqZones.All)
        {
            Assert.True(world.TryTeleportHqZone(playerId, zone.ToString(), out string reason), reason);
            Assert.Equal(zone, world.Players[playerId].HqZone);
            Assert.Equal(HqZones.Spawn(zone), world.Players[playerId].AvatarPosition);
        }

        // Invalid zone rejected.
        Assert.False(world.TryTeleportHqZone(playerId, "unknown", out _));
    }
}
