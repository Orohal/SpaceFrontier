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

        // Undock releases control back to the player.
        Assert.True(world.TryUndockHq(playerId, out string undockReason), undockReason);
        Assert.False(world.Players[playerId].Docked);
        Assert.False(world.Players[playerId].AvatarActive);
    }

    [Fact]
    public void Ship_AutoDocksInHqProximityWithoutAvatarMode()
    {
        var world = new SimulationWorld();
        var playerId = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var ship = world.GetPlayerShip(playerId)!;

        // Fly into HQ proximity with thrust, no ToggleAvatar command.
        ship.Position = new Vector3(0f, 12f, 80f);
        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, Thrust = 1f }
        });

        Assert.True(world.Players[playerId].Docked, "Schiff muss automatisch andocken");
        Assert.Equal(new Vector3(0f, 2.5f, -35f), ship.Position);
        Assert.Equal(Vector3.Zero, ship.Velocity);
        Assert.Contains(world.Events, e => e.StartsWith("AutoLanding:"));

        // Subsequent flight input must not move the docked ship.
        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 2, Thrust = 1f }
        });
        Assert.Equal(new Vector3(0f, 2.5f, -35f), ship.Position);
    }

    [Fact]
    public void AvatarRightTurn_TurnsTowardsPositiveX()
    {
        var world = new SimulationWorld();
        var playerId = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var ship = world.GetPlayerShip(playerId)!;
        ship.Position = new Vector3(0f, 2.5f, 10f);

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true }
        });
        Assert.True(world.Players[playerId].Docked);

        // Positive Rotation.Y = right turn.
        for (int i = 0; i < 10; i++)
            world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
            {
                [playerId] = new PlayerCommand { Sequence = i + 2, Rotation = new Vector3(0f, 1f, 0f) }
            });

        Vector3 forward = SpaceMath.Rotate(SpaceMath.Forward, world.Players[playerId].AvatarOrientation);
        Assert.True(forward.X > 0.1f, $"Rechtsdrehung muss Richtung +X zeigen, war {forward}");
    }

    [Fact]
    public void AvatarFreeLook_SupportsPitchUpAndDown()
    {
        var world = new SimulationWorld();
        var playerId = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var ship = world.GetPlayerShip(playerId)!;
        ship.Position = new Vector3(0f, 2.5f, 10f);

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true }
        });

        for (int i = 0; i < 20; i++)
            world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
            {
                [playerId] = new PlayerCommand { Sequence = i + 2, Rotation = new Vector3(1f, 0f, 0f) }
            });
        Assert.True(world.Players[playerId].AvatarPitch > 20f, "Maus/Taste hoch muss nach oben schauen");

        for (int i = 0; i < 60; i++)
            world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
            {
                [playerId] = new PlayerCommand { Sequence = i + 22, Rotation = new Vector3(-1f, 0f, 0f) }
            });
        Assert.True(world.Players[playerId].AvatarPitch < -20f, "Maus/Taste runter muss nach unten schauen");
        Assert.True(world.Players[playerId].AvatarPitch >= -60f);
    }
}
