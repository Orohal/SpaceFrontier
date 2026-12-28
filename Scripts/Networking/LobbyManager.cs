using System.Text.Json;
using System.IO;
using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Networking.Protocol;

namespace SpaceFrontier.Networking;

/// <summary>
/// Join handshake and lobby state (max 10 players including host).
/// All client requests are validated on the host using the authenticated RPC sender peer ID.
/// </summary>
public partial class LobbyManager : Node
{
    private readonly Dictionary<long, Guid> _tokens = [];
    private readonly RateLimiter _inputLimiter = new(30, 20);

    public void SendJoinRequest()
    {
        var net = GetParent<NetworkManager>();
        var token = LoadOrCreateReconnectToken(net);
        _tokens[1] = token;
        Console.WriteLine($"[LOBBY] SendJoinRequest: name={net.PlayerName} token={token} IsServer={Multiplayer.IsServer()}");
        RpcId(1, nameof(RequestJoin), net.PlayerName, token.ToString("N"));
    }

    private static Guid LoadOrCreateReconnectToken(NetworkManager net)
    {
        // Persist token per server endpoint + player name so a reconnect reuses the same identity
        // (server keeps the player/ship parked on disconnect).
        string key = $"{net.Address}:{net.Port}:{net.PlayerName}".ToLowerInvariant();
        string safe = string.Concat(key.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ':' ? c : '_'));
        string dir = ProjectSettings.GlobalizePath("user://Network");
        string path = Path.Combine(dir, $"reconnect_{safe}.token");
        try
        {
            if (File.Exists(path))
            {
                string text = File.ReadAllText(path).Trim();
                if (Guid.TryParse(text, out var existing) && existing != Guid.Empty)
                    return existing;
            }
            Directory.CreateDirectory(dir);
            var created = Guid.NewGuid();
            File.WriteAllText(path, created.ToString("N"));
            return created;
        }
        catch
        {
            // Fallback: session-only token (server-side name reclaim still prevents duplicates).
            return Guid.NewGuid();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false)]
    private void RequestJoin(string playerName, string reconnectToken)
    {
        RequestJoinSecure(playerName, reconnectToken, "");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false)]
    private void RequestJoinSecure(string playerName, string reconnectToken, string serverPassword)
    {
        var net = GetParent<NetworkManager>();
        if (!Multiplayer.IsServer()) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (!net.ConnectionGuard.AllowConnection(sender.ToString()))
        {
            RpcId(sender, nameof(ReceiveJoinResponse), false, sender, "", "Zu viele Verbindungsversuche", 0);
            return;
        }
        if (!Guid.TryParse(reconnectToken, out var token)) return;

        if (net.MaintenanceMode)
        {
            RpcId(sender, nameof(ReceiveJoinResponse), false, sender, "", "Server im Wartungsmodus", net.World.Players.Count);
            return;
        }
        if (!net.AllowNewPlayers && !_tokens.ContainsKey(sender))
        {
            // allow reconnects but block brand-new joins when disabled
            var existing = net.World.Players.Values.Any(p => p.ReconnectToken == token);
            if (!existing)
            {
                RpcId(sender, nameof(ReceiveJoinResponse), false, sender, "", "Neue Spieler sind derzeit nicht erlaubt", net.World.Players.Count);
                return;
            }
        }
        if (!string.IsNullOrEmpty(net.ServerPassword) && !string.Equals(serverPassword, net.ServerPassword, StringComparison.Ordinal))
        {
            RpcId(sender, nameof(ReceiveJoinResponse), false, sender, "", "Ungültiges Serverpasswort", net.World.Players.Count);
            return;
        }
        if (net.World.Players.Count >= Math.Clamp(net.MaxPlayers, 1, 10))
        {
            RpcId(sender, nameof(ReceiveJoinResponse), false, sender, "", "Maximale Spieleranzahl erreicht", net.World.Players.Count);
            return;
        }

        var response = net.World.TryJoin(sender, playerName, token);
        if (response.Accepted)
        {
            _tokens[sender] = token;
            net.Players.Register(response.PeerId, EntityId.Parse(response.PlayerId), response.PlayerId, playerName);
        }
        RpcId(sender, nameof(ReceiveJoinResponse),
            response.Accepted, response.PeerId, response.PlayerId, response.Reason, response.PlayerCount);

        if (response.Accepted)
        {
            GD.Print($"Spieler beigetreten: {playerName} (Peer {sender}, {response.PlayerCount}/{net.MaxPlayers})");
            net.Events.Publish($"PlayerJoined:{playerName}");
            net.Persistence.SaveNow("Spieler beigetreten");
            BroadcastLobby();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false)]
    private void ReceiveJoinResponse(bool accepted, long peerId, string playerId, string reason, int playerCount)
    {
        var net = GetParent<NetworkManager>();
        if (accepted)
        {
            net.LocalPlayerId = EntityId.Parse(playerId);
            net.SetStatus($"Beigetreten als {net.PlayerName} ({playerCount}/10)");
            net.Events.Publish("ConnectedToWorld");
        }
        else
        {
            net.SetStatus($"Beitritt abgelehnt: {reason}");
            net.StopSession();
        }
    }

    public void BroadcastLobby()
    {
        var net = GetParent<NetworkManager>();
        if (!Multiplayer.IsServer()) return;
        var entries = net.Players.GetSnapshot();
        string json = JsonSerializer.Serialize(entries);
        Rpc(nameof(ReceiveLobbyState), json);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false)]
    private void ReceiveLobbyState(string json)
    {
        var net = GetParent<NetworkManager>();
        try
        {
            var entries = JsonSerializer.Deserialize<List<LobbyEntry>>(json);
            if (entries is not null) net.Players.ApplyLobby(entries);
        }
        catch (JsonException ex) { GD.PrintErr($"Ungültiger Lobby-State: {ex.Message}"); }
    }

    /// <summary>Client input. Host validates sequence and bounds; never trusts client positions or damage.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void SendInput(byte[] payload)
    {
        var net = GetParent<NetworkManager>();
        if (!Multiplayer.IsServer() || payload.Length > 256) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (!net.Players.TryGetPlayerId(sender, out var playerId)) return;
        if (!_inputLimiter.TryConsume(sender))
        {
            GD.PrintErr($"Rate limit exceeded for peer {sender}");
            return;
        }
        try
        {
            var cmd = NetworkCodec.DecodeCommand(payload).Validate();
            if (!net.ReplayGuard.Accept(sender, cmd.Nonce))
            {
                GD.PrintErr($"Replay rejected from peer {sender}");
                return;
            }
            net.Replication.EnqueueCommand(playerId, cmd);
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException or ArgumentException)
        {
            GD.PrintErr($"Ungültiges Input-Paket von Peer {sender}: {ex.Message}");
        }
    }

    public void SubmitInput(PlayerCommand command)
    {
        if (!Multiplayer.HasMultiplayerPeer()) return;
        RpcId(1, nameof(SendInput), NetworkCodec.Encode(command));
    }

    /// <summary>Client build/economy/mission request with unique operation ID for idempotency.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false)]
    private void SendAction(string json)
    {
        var net = GetParent<NetworkManager>();
        if (!Multiplayer.IsServer() || json.Length > 2048) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (!net.Players.TryGetPlayerId(sender, out var playerId)) return;
        try
        {
            var action = JsonSerializer.Deserialize<ClientAction>(json);
            if (action is null || string.IsNullOrWhiteSpace(action.OperationId)) return;
            net.ExecuteAuthoritativeAction(playerId, action);
        }
        catch (JsonException ex) { GD.PrintErr($"Ungültige Aktion von Peer {sender}: {ex.Message}"); }
    }

    public void SubmitAction(ClientAction action)
    {
        if (!Multiplayer.HasMultiplayerPeer()) return;
        RpcId(1, nameof(SendAction), JsonSerializer.Serialize(action));
    }
}

public sealed record LobbyEntry(long PeerId, string PlayerId, string Name, int Role, bool Connected);
public sealed record ClientAction(string Kind, string Value, string OperationId, int Amount = 0);



