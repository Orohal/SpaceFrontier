using System.Collections.Concurrent;
using Godot;
using SpaceFrontier.Gameplay;
using Vec3 = System.Numerics.Vector3;
using SpaceFrontier.Core;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Networking.Sync;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Networking;

/// <summary>
/// 20 Hz authoritative delta replication with relevance filtering, client-side interpolation,
/// prediction and server reconciliation.
/// </summary>
public partial class ReplicationManager : Node
{
    private readonly ConcurrentQueue<(EntityId PlayerId, PlayerCommand Command)> _incoming = new();
    private readonly Dictionary<EntityId, Interpolator> _interpolators = [];
    private readonly ClientPredictor _predictor = new();
    private double _replicationTimer;
    private double _renderTime;
    private long _localSequence;
    private int _lastResourcesHash;
    private WorldDelta? _lastDelta;

    public WorldDelta? LastDelta => _lastDelta;
    public long LocalSequence => _localSequence;
    public ClientPredictor Predictor => _predictor;
    public IReadOnlyDictionary<EntityId, Interpolator> Interpolators => _interpolators;
    public WorldDelta HostTickDelta { get; private set; } = new(0, 0, 0, [], [], [], [], [], []);

    public PlayerCommand CreateLocalCommand(
        float thrust, Vec3 strafe, Vec3 rotation, bool boost, bool fire, EntityId? targetId)
    {
        var cmd = new PlayerCommand
        {
            Sequence = ++_localSequence,
            Nonce = Random.Shared.NextInt64(),
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Thrust = thrust,
            Strafe = strafe,
            Rotation = rotation,
            Boost = boost,
            Fire = fire,
            TargetId = targetId
        }.Validate();
        return cmd;
    }

    public void SubmitLocalCommand(PlayerCommand command)
    {
        var net = GetParent<NetworkManager>();
        if (net.IsHost)
            EnqueueCommand(net.LocalPlayerId, command);
        else
        {
            _predictor.Record(command.Sequence, command);
            net.Lobby.SubmitInput(command);
        }
    }

    public void EnqueueCommand(EntityId playerId, PlayerCommand command) => _incoming.Enqueue((playerId, command));

    public Dictionary<EntityId, PlayerCommand> ConsumeCommands() => CommandBatch.Merge(DrainIncoming());

    private IEnumerable<(EntityId, PlayerCommand)> DrainIncoming()
    {
        while (_incoming.TryDequeue(out var item)) yield return item;
    }

    public void TickReplication(double delta)
    {
        var net = GetParent<NetworkManager>();
        if (!net.IsHost) return;
        _replicationTimer += delta;
        if (_replicationTimer < SimulationWorld.FixedTickSeconds) return;
        _replicationTimer %= SimulationWorld.FixedTickSeconds;

        int resHash = net.World.Resources.GetHashCode();
        HostTickDelta = net.World.CreateDelta(0);
        _lastResourcesHash = resHash;

        foreach (var player in net.World.Players.Values.Where(p => p.Connected && p.PeerId != 1))
        {
            var filtered = net.Relevance.Filter(HostTickDelta, net.World, player.Id);
            byte[] payload = NetworkCodec.Encode(filtered);
            RpcId(player.PeerId, nameof(ReceiveWorldDelta), payload);
        }

        var events = net.World.Events;
        if (events.Count > 0) net.Events.PublishMany(events);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveWorldDelta(byte[] payload)
    {
        if (Multiplayer.IsServer()) return;
        try
        {
            var deltaPacket = NetworkCodec.DecodeDelta(payload);
            _lastDelta = deltaPacket;
            _lastResourcesHash = deltaPacket.ResourcesHash;
            var net = GetParent<NetworkManager>();
            foreach (var a in deltaPacket.Avatars ?? [])
                net.ReplicatedAvatars[a.PlayerId] = a;
            double now = Time.GetUnixTimeFromSystem();

            foreach (var ship in deltaPacket.ChangedShips)
            {
                if (!_interpolators.TryGetValue(ship.Id, out var interp))
                {
                    interp = new Interpolator();
                    _interpolators[ship.Id] = interp;
                }
                interp.AddSample(new TransformSample(now, ship.Position, ship.Orientation, ship.Velocity));
            }

            foreach (var id in deltaPacket.RemovedShips)
            {
                _interpolators.Remove(id);
                net.Registry.Remove(id);
            }

            if (deltaPacket.Events.Count > 0) net.Events.PublishMany(deltaPacket.Events);
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException or ArgumentException)
        {
            GD.PrintErr($"Ungültiges Delta-Paket: {ex.Message}");
        }
    }

    public override void _Process(double delta)
    {
        _renderTime += delta;
        var net = GetParent<NetworkManager>();
        if (net.IsClient)
        {
            foreach (var (id, interp) in _interpolators)
            {
                var (pos, rot) = interp.Evaluate(_renderTime);
                net.Registry.ApplyTransform(id, pos, rot);
            }
        }
        else if (net.IsHost)
        {
            foreach (var ship in net.World.Ships.Values)
            {
                var node = net.Registry.Get(ship.Id);
                if (node is not null)
                {
                    node.Position = new Godot.Vector3(ship.Position.X, ship.Position.Y, ship.Position.Z);
                    node.Quaternion = new Godot.Quaternion(ship.Orientation.X, ship.Orientation.Y, ship.Orientation.Z, ship.Orientation.W);
                }
            }
        }
    }
}

