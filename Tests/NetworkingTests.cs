using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Networking.Sync;
using SpaceFrontier.Ships;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class NetworkingTests
{
    [Fact]
    public void Codec_RoundTripsCommandAndDelta()
    {
        var target = EntityId.New();
        var cmd = new PlayerCommand
        {
            Sequence = 42, Thrust = 0.75f,
            Strafe = new Vector3(0.2f, -0.4f, 0f),
            Rotation = new Vector3(0.3f, -0.1f, 0.5f),
            Boost = true, Fire = true, TargetId = target
        };
        var decoded = NetworkCodec.DecodeCommand(NetworkCodec.Encode(cmd));
        Assert.Equal(cmd.Sequence, decoded.Sequence);
        Assert.Equal(cmd.Thrust, decoded.Thrust);
        Assert.Equal(cmd.Strafe, decoded.Strafe);
        Assert.Equal(cmd.Rotation, decoded.Rotation);
        Assert.True(decoded.Boost);
        Assert.True(decoded.Fire);
        Assert.Equal(target, decoded.TargetId);

        var ship = new ShipState
        {
            Id = EntityId.New(), OwnerId = EntityId.New(),
            Position = new Vector3(12f, -3f, 40f),
            Orientation = SpaceMath.FromEulerDegrees(10f, 25f, -5f),
            Velocity = new Vector3(1f, 2f, -3f),
            Hull = 77f, Shield = 12f, Energy = 60f, Version = 9
        };
        var delta = new WorldDelta(100, 5.0, 1234,
            [ship], [EntityId.New()], [], [], ["TestEvent"]);
        var decodedDelta = NetworkCodec.DecodeDelta(NetworkCodec.Encode(delta));
        Assert.Equal(100, decodedDelta.Tick);
        Assert.Equal(1234, decodedDelta.ResourcesHash);
        Assert.Single(decodedDelta.ChangedShips);
        Assert.Equal(ship.Id, decodedDelta.ChangedShips[0].Id);
        Assert.Equal(ship.Position, decodedDelta.ChangedShips[0].Position);
        Assert.Equal("TestEvent", decodedDelta.Events[0]);
    }

    [Fact]
    public void Interpolator_BlendsBetweenSamplesAndExtrapolatesBriefly()
    {
        var interp = new Interpolator(interpolationDelay: 0.1, maxExtrapolation: 0.1);
        interp.AddSample(new TransformSample(0.0, Vector3.Zero, Quaternion.Identity, new Vector3(0f, 0f, -10f)));
        interp.AddSample(new TransformSample(0.2, new Vector3(0f, 0f, -20f), Quaternion.Identity, new Vector3(0f, 0f, -10f)));

        var (mid, _) = interp.Evaluate(0.2); // renderTime - delay = 0.1
        Assert.Equal(-10f, mid.Z, 2);

        var (late, _) = interp.Evaluate(0.35); // target = 0.25 => 0.05s extrapolation at -10 m/s
        Assert.InRange(late.Z, -20.6f, -20.4f);
    }

    [Fact]
    public void ClientPredictor_ReconcilesAgainstAuthoritativeState()
    {
        var predictor = new ClientPredictor();
        var input = new PlayerCommand { Sequence = 1, Thrust = 1f };
        predictor.Record(1, input);
        var auth = new ShipState { DefinitionId = ShipDefinition.Fighter.Id, Position = Vector3.Zero, Velocity = Vector3.Zero };

        var predicted = predictor.Predict(auth, 0, 0.05f);
        Assert.True(predicted.Position.Z < 0f);
        Assert.Equal(1, predictor.PendingCount);

        predictor.Reconcile(auth, 1, 0.05f);
        Assert.Equal(0, predictor.PendingCount);
        Assert.Equal(1, predictor.LastAckedSequence);
    }

    [Fact]
    public void RelevanceFilter_ExcludesDistantShipsButKeepsOwnedShip()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Host", Guid.NewGuid());
        var hostId = EntityId.Parse(join.PlayerId);
        var own = world.Ships[world.Players[hostId].ActiveShipId];
        var far = world.SpawnShip(EntityId.New(), ShipDefinition.Fighter.Id,
            new Vector3(9000f, 0f, 0f), "ashen_syndicate", false, true);
        var near = world.SpawnShip(EntityId.New(), ShipDefinition.Fighter.Id,
            new Vector3(100f, 0f, 0f), "ashen_syndicate", false, true);

        var delta = new WorldDelta(1, 0.05, 0, [own, far, near], [], [], [], []);
        var filtered = new RelevanceFilter { DefaultRadius = 1800f }.Filter(delta, world, hostId);
        Assert.Contains(filtered.ChangedShips, s => s.Id == own.Id);
        Assert.Contains(filtered.ChangedShips, s => s.Id == near.Id);
        Assert.DoesNotContain(filtered.ChangedShips, s => s.Id == far.Id);
    }

    [Fact]
    public void TenSimulatedPlayers_SnapshotDeltaRemainsBoundedAndAuthorityHolds()
    {
        var world = new SimulationWorld();
        var commands = new Dictionary<EntityId, PlayerCommand>();
        for (int i = 0; i < 10; i++)
        {
            var res = world.TryJoin(i + 1, $"P{i}", Guid.NewGuid());
            Assert.True(res.Accepted);
            commands[EntityId.Parse(res.PlayerId)] = new PlayerCommand { Sequence = 1, Thrust = 0.5f, Fire = true };
        }
        world.SpawnInitialAi(2);
        for (int t = 0; t < 200; t++)
        {
            foreach (var key in commands.Keys.ToList())
                commands[key] = commands[key] with { Sequence = t + 2 };
            world.Step(SimulationWorld.FixedTickSeconds, commands);
        }
        Assert.Equal(200, world.Tick);
        Assert.Equal(10, world.Players.Count);
        Assert.Equal(12, world.Ships.Count);
        var snap = world.CreateSnapshot();
        Assert.Equal(200, snap.Tick);
        var delta = world.CreateDelta(0);
        Assert.True(NetworkCodec.Encode(delta).Length < 64 * 1024, "Delta muss für 10 Spieler kompakt bleiben");
    }
}
