using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Networking.Sync;

namespace SpaceFrontier.Networking;

/// <summary>
/// Central multiplayer facade. Hosts a player-hosted ENet server in-process (authoritative)
/// or connects as a client. All child manager node paths are identical on host and clients
/// so Godot RPC routing resolves to the same remote methods.
/// </summary>
public partial class NetworkManager : Node
{
    public SimulationWorld World { get; } = new();
    public HostManager Host { get; private set; } = null!;
    public ClientManager Client { get; private set; } = null!;
    public LobbyManager Lobby { get; private set; } = null!;
    public SessionManager Session { get; private set; } = null!;
    public PlayerManager Players { get; private set; } = null!;
    public ReplicationManager Replication { get; private set; } = null!;
    public NetworkObjectRegistry Registry { get; private set; } = null!;
    public NetworkEventSystem Events { get; private set; } = null!;
    public PersistenceManager Persistence { get; private set; } = null!;
    public PermissionManager Permissions { get; private set; } = null!;
    public RelevanceFilter Relevance { get; } = new();

    public bool IsHost => Multiplayer.IsServer();
    public bool IsClient => Multiplayer.HasMultiplayerPeer() && !Multiplayer.IsServer();
    public long LocalPeerId => Multiplayer.GetUniqueId();
    public EntityId LocalPlayerId { get; set; }
    public string PlayerName { get; set; } = "Kommandant";
    public string Status { get; set; } = "Getrennt";
    public int Port { get; set; } = 7777;
    public string Address { get; set; } = "127.0.0.1";
    public bool InSession { get; private set; }
    public ConnectionGuard ConnectionGuard { get; } = new();
    public ReplayGuard ReplayGuard { get; } = new();
    public Dictionary<EntityId, AvatarState> ReplicatedAvatars { get; } = [];
    public bool AllowNewPlayers { get; set; } = true;
    public bool MaintenanceMode { get; set; } = false;
    public string ServerPassword { get; set; } = "";
    public int MaxPlayers { get; set; } = 10;

    public event Action<string>? StatusChanged;
    public event Action? SessionStarted;
    public event Action? SessionEnded;

    public static NetworkManager? Instance { get; private set; }

    public override void _Ready()
    {
        Instance = this;
        Host = AddChildManager<HostManager>("HostManager");
        Client = AddChildManager<ClientManager>("ClientManager");
        Lobby = AddChildManager<LobbyManager>("LobbyManager");
        Session = AddChildManager<SessionManager>("SessionManager");
        Players = AddChildManager<PlayerManager>("PlayerManager");
        Replication = AddChildManager<ReplicationManager>("ReplicationManager");
        Registry = AddChildManager<NetworkObjectRegistry>("NetworkObjectRegistry");
        Events = AddChildManager<NetworkEventSystem>("NetworkEventSystem");
        Persistence = AddChildManager<PersistenceManager>("PersistenceManager");
        Permissions = AddChildManager<PermissionManager>("PermissionManager");

        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    private T AddChildManager<T>(string name) where T : Node, new()
    {
        var node = new T { Name = name };
        AddChild(node);
        return node;
    }

    public bool StartNewGame(int port, string playerName)
    {
        Persistence.DeleteSave();
        World.Reset();
        Port = Mathf.Clamp(port, 1024, 65535);
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host" : playerName.Trim();
        if (!Host.Start(Port, PlayerName, loadSavedWorld: false))
        {
            SetStatus("Neues Spiel fehlgeschlagen");
            return false;
        }
        InSession = true;
        SetStatus($"Neues Spiel gestartet auf UDP:{Port}");
        var join = World.TryJoin(1, PlayerName, Guid.NewGuid());
        if (join.Accepted) LocalPlayerId = EntityId.Parse(join.PlayerId);
        SessionStarted?.Invoke();
        return true;
    }

    public bool StartHost(int port, string playerName, bool loadSavedWorld = true)
    {
        Port = Mathf.Clamp(port, 1024, 65535);
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host" : playerName.Trim();
        if (!Host.Start(Port, PlayerName, loadSavedWorld))
        {
            SetStatus("Host-Start fehlgeschlagen");
            return false;
        }
        InSession = true;
        SetStatus($"Host aktiv auf UDP:{Port}");
        var join = World.TryJoin(1, PlayerName, Guid.NewGuid());
        if (join.Accepted) LocalPlayerId = EntityId.Parse(join.PlayerId);
        SessionStarted?.Invoke();
        return true;
    }

    /// <summary>Starts an authoritative headless server without creating a local player slot.</summary>
    public bool StartDedicatedServer(int port, bool loadSavedWorld = true, string? dbPath = null)
    {
        Port = Mathf.Clamp(port, 1024, 65535);
        PlayerName = "SERVER";
        if (dbPath != null) Persistence.Configure(dbPath);
        if (!Host.StartDedicated(Port, loadSavedWorld))
        {
            SetStatus("Dedicated-Server-Start fehlgeschlagen");
            return false;
        }
        InSession = true;
        SetStatus($"Dedicated Server aktiv auf UDP:{Port}");
        SessionStarted?.Invoke();
        return true;
    }

    public bool JoinGame(string address, int port, string playerName)
    {
        Address = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
        Port = Mathf.Clamp(port, 1024, 65535);
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Spieler" : playerName.Trim();
        if (!Client.Connect(Address, Port))
        {
            SetStatus("Verbindung fehlgeschlagen");
            return false;
        }
        SetStatus($"Verbinde zu {Address}:{Port} …");
        return true;
    }

    public void StopSession()
    {
        if (!InSession) return;
        if (IsHost)
        {
            Persistence.SaveNow("Host-Shutdown");
            World.Freeze();
        }
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = null;
        InSession = false;
        LocalPlayerId = default;
        Registry.ClearAll();
        SetStatus("Getrennt");
        SessionEnded?.Invoke();
    }

    public void SetStatus(string status)
    {
        Status = status;
        StatusChanged?.Invoke(status);
    }

    /// <summary>Single server-authoritative entry point for all non-flight client requests.</summary>
    public void ExecuteAuthoritativeAction(EntityId actor, ClientAction action)
    {
        if (!IsHost || World.WorldFrozen) return;
        bool ok;
        string reason = "";
        switch (action.Kind)
        {
            case "BuildModule":
                ok = World.TryBuildModule(actor, Enum.Parse<SpaceFrontier.Stations.ModuleType>(action.Value, true),
                    action.OperationId, out reason);
                break;
            case "UpgradeModule":
                ok = World.TryUpgradeModule(actor, Guid.Parse(action.Value), action.OperationId, out reason);
                break;
            case "BuildShip":
                var built = World.Economy.TryBuildShip(actor, action.Value, actor, action.OperationId, World.Tick, out reason);
                ok = built is not null;
                if (built is not null)
                {
                    built.IsPlayerControlled = true;
                    built.FactionId = "player_shared";
                    World.RegisterShip(built);
                    if (World.Players.TryGetValue(actor, out var owner)) owner.ActiveShipId = built.Id;
                }
                break;
            case "StartMission":
                ok = World.TryStartMission(actor, action.Value, action.OperationId, out reason);
                break;
            case "TeleportHqZone":
                ok = World.TryTeleportHqZone(actor, action.Value, out reason);
                break;
            case "UndockHq":
                ok = World.TryUndockHq(actor, out reason);
                break;
            case "DepositResources":
                ok = World.Economy.TryDeposit(actor, new SpaceFrontier.Economy.ResourceSet { Alloy = Math.Max(0, action.Amount) },
                    World.Tick, out reason);
                break;
            case "Trade":
                var parts = action.Value.Split('>');
                ok = parts.Length == 2 && World.Economy.TryTrade(actor, parts[0], parts[1], Math.Max(0, action.Amount), World.Tick, out reason);
                break;
            case "Research":
                ok = World.Economy.TryResearch(actor, action.Value, action.OperationId, World.Tick, out reason);
                break;
            case "RepairShip":
                ok = World.Players.TryGetValue(actor, out var rp) && World.Ships.TryGetValue(rp.ActiveShipId, out var rs)
                    && World.Economy.TryRepair(actor, rs, action.OperationId, World.Tick, out reason);
                break;
            default:
                ok = false; reason = "Unbekannte Aktion";
                break;
        }
        Events.Publish($"ActionResult:{action.Kind}:{(ok ? "OK" : reason)}");
        if (ok)
        {
            Persistence.SaveNow($"Aktion {action.Kind}");
            Lobby.BroadcastLobby();
        }
    }

    private void OnPeerConnected(long peerId)
    {
        SetStatus($"Peer {peerId} verbunden");
        Events.Publish($"PeerConnected:{peerId}");
    }

    private void OnPeerDisconnected(long peerId)
    {
        if (IsHost)
        {
            World.DisconnectPeer(peerId);
            Players.RemoveByPeer(peerId);
            Lobby.BroadcastLobby();
        }
        SetStatus($"Peer {peerId} getrennt");
        Events.Publish($"PeerDisconnected:{peerId}");
    }

    private void OnConnectedToServer()
    {
        InSession = true;
        SetStatus("Verbunden – registriere Spieler …");
        Lobby.SendJoinRequest();
        SessionStarted?.Invoke();
    }

    private void OnConnectionFailed()
    {
        SetStatus($"Verbindung zu {Address}:{Port} fehlgeschlagen");
    }

    private void OnServerDisconnected()
    {
        InSession = false;
        Registry.ClearAll();
        SetStatus("Host hat die Sitzung beendet – Welt gespeichert");
        SessionEnded?.Invoke();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && IsHost)
        {
            Persistence.SaveNow("Fenster geschlossen");
            World.Freeze();
        }
    }
}








