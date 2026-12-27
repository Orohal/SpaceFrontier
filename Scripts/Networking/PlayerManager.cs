using Godot;
using SpaceFrontier.Core;

namespace SpaceFrontier.Networking;

/// <summary>Maps Godot peer IDs to stable player Guids and maintains the lobby roster.</summary>
public partial class PlayerManager : Node
{
    private readonly Dictionary<long, EntityId> _peerToPlayer = [];
    private readonly Dictionary<EntityId, long> _playerToPeer = [];
    private readonly List<LobbyEntry> _lobby = [];

    public IReadOnlyList<LobbyEntry> Lobby => _lobby;

    public void Register(long peerId, EntityId playerId, string playerIdText, string name)
    {
        _peerToPlayer[peerId] = playerId;
        _playerToPeer[playerId] = peerId;
        int role = 8;
        var net = GetParent<NetworkManager>();
        if (net?.World.Players.TryGetValue(playerId, out var p) == true) role = (int)p.Role;
        _lobby.RemoveAll(e => e.PeerId == peerId || e.PlayerId == playerIdText);
        _lobby.Add(new LobbyEntry(peerId, playerIdText, name, role, true));
    }

    public bool TryGetPlayerId(long peerId, out EntityId playerId) => _peerToPlayer.TryGetValue(peerId, out playerId);
    public bool TryGetPeerId(EntityId playerId, out long peerId) => _playerToPeer.TryGetValue(playerId, out peerId);

    public void RemoveByPeer(long peerId)
    {
        _peerToPlayer.Remove(peerId);
        foreach (var kv in _playerToPeer.Where(kv => kv.Value == peerId).ToArray()) _playerToPeer.Remove(kv.Key);
        _lobby.RemoveAll(e => e.PeerId == peerId);
        GetParent<NetworkManager>().Lobby.BroadcastLobby();
    }

    public List<LobbyEntry> GetSnapshot() => [.. _lobby];

    public void ApplyLobby(List<LobbyEntry> entries)
    {
        _lobby.Clear();
        _lobby.AddRange(entries);
        _peerToPlayer.Clear();
        _playerToPeer.Clear();
        foreach (var e in entries)
        {
            var id = EntityId.Parse(e.PlayerId);
            _peerToPlayer[e.PeerId] = id;
            _playerToPeer[id] = e.PeerId;
        }
    }

    public void Clear()
    {
        _lobby.Clear();
        _peerToPlayer.Clear();
        _playerToPeer.Clear();
    }
}
