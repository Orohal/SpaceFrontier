using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class PlayerAvatarTests
{
    [Fact]
    public void AvatarCalibration_IsFixedAt180Meters()
    {
        Assert.Equal(1.80f, PlayerAvatar.HeightMeters);
    }

    [Fact]
    public void Dieter_ReceivesAvatarAndCanToggleControl()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Dieter", Guid.NewGuid());
        Assert.True(join.Accepted);
        var playerId = EntityId.Parse(join.PlayerId);
        var player = world.Players[playerId];

        Assert.True(player.HasAvatar);
        Assert.False(player.AvatarActive);

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true }
        });

        Assert.True(player.AvatarActive);
        Assert.Contains("AvatarToggled:Dieter:True", world.Events);
    }

    [Fact]
    public void DieterAvatar_MovesInsideShipAndStaysClamped()
    {
        var world = new SimulationWorld();
        var playerId = EntityId.Parse(world.TryJoin(1, "Dieter", Guid.NewGuid()).PlayerId);
        var player = world.Players[playerId];
        var ship = world.GetPlayerShip(playerId)!;

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true }
        });
        var start = player.AvatarPosition;

        for (int i = 0; i < 100; i++)
            world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
            {
                [playerId] = new PlayerCommand { Sequence = i + 2, Thrust = 1f, AvatarControl = true }
            });

        Assert.NotEqual(start, player.AvatarPosition);
        // Avatar remains within ship interior bounds (feet at y=0.90 relative to ship).
        Vector3 rel = player.AvatarPosition - ship.Position;
        Assert.InRange(rel.Y, 0.85f, 0.95f);
        Assert.True(rel.X >= -1.1f && rel.X <= 1.1f);
        Assert.True(rel.Z >= -1.7f && rel.Z <= 1.4f);
    }

    [Fact]
    public void AvatarCodec_RoundTripsFlags()
    {
        var cmd = new PlayerCommand { Sequence = 9, AvatarControl = true, ToggleAvatar = true, Thrust = 0.5f };
        var decoded = NetworkCodec.DecodeCommand(NetworkCodec.Encode(cmd));
        Assert.True(decoded.AvatarControl);
        Assert.True(decoded.ToggleAvatar);
        Assert.Equal(0.5f, decoded.Thrust);
    }

    [Fact]
    public void AvatarInput_DoesNotMoveShip()
    {
        var world = new SimulationWorld();
        var playerId = EntityId.Parse(world.TryJoin(1, "Dieter", Guid.NewGuid()).PlayerId);
        var ship = world.GetPlayerShip(playerId)!;
        var startShipPos = ship.Position;

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
        {
            [playerId] = new PlayerCommand { Sequence = 1, ToggleAvatar = true, Thrust = 1f }
        });
        // Ship may have moved on toggle tick before parking; record after toggle.
        var parkedShipPos = ship.Position;
        var avatarStart = world.Players[playerId].AvatarPosition;

        for (int i = 0; i < 40; i++)
            world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>
            {
                [playerId] = new PlayerCommand { Sequence = i + 2, Thrust = 1f, Strafe = new Vector3(1f, 0f, 0f), AvatarControl = true }
            });

        Assert.Equal(parkedShipPos, ship.Position);
        Assert.Equal(Vector3.Zero, ship.Velocity);
        Assert.NotEqual(avatarStart, world.Players[playerId].AvatarPosition);
    }
}
