using Godot;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking;

namespace SpaceFrontier.DedicatedServer;

public partial class ServerMain : Node
{
    private ServerConfiguration _config = new();
    private ServerLogging? _log;
    private NetworkManager _net = null!;
    private double _statusTimer;
    private bool _stopping;
    private readonly Queue<string> _console = new();
    private Thread? _consoleThread;

    public override void _Ready()
    {
        string configPath = ResolvePath("config/server.ini");
        _config = ServerConfiguration.Load(configPath);
        _log = new ServerLogging(ResolvePath(_config.LogDirectory), _config.LogLevel);
        _log.Info($"SPACE FRONTIER Dedicated Server starting (world={_config.WorldId}, port={_config.Port}, max={_config.MaxPlayers}, tick={_config.TickRate})");

        _net = new NetworkManager { Name = "NetworkManager" };
        // Add to /root (not to ServerMain) so RPC node paths match the client autoload layout (/root/NetworkManager/...).
        GetTree().Root.CallDeferred("add_child", _net);
        CallDeferred(nameof(ConfigureNetworkManager));
    }

    private void ConfigureNetworkManager()
    {
        _net.StatusChanged += s => _log?.Info($"[NET] {s}");
        _net.Events.EventPublished += e => _log?.Debug($"[EVENT] {e}");
        SimulationWorld.FixedTickSeconds = 1f / Math.Clamp(_config.TickRate, 5, 60);
        _net.MaxPlayers = Math.Clamp(_config.MaxPlayers, 1, 10);
        _net.AllowNewPlayers = _config.AllowNewPlayers;
        _net.MaintenanceMode = _config.MaintenanceMode;
        _net.ServerPassword = _config.ServerPassword ?? "";

        string dbPath = ResolvePath(_config.DatabasePath);
        _net.Persistence.Configure(dbPath, _config.SaveSlot);
        bool started = _net.StartDedicatedServer(_config.Port, loadSavedWorld: true, dbPath: dbPath);
        if (!started)
        {
            _log?.Error("Failed to start ENet host. Port may be in use.");
            GetTree().Quit(1);
            return;
        }

        _log?.Info($"Server ready. UDP port {_config.Port}, max players {_net.MaxPlayers}, autosave {_config.AutosaveIntervalSeconds}s, db={dbPath}");
        _log?.Info("Console commands: status | players | kick <name|peerId> | save | backup | announce <msg> | maintenance <on|off> | shutdown | help");

        StartConsoleThread();
    }

    public override void _Process(double delta)
    {
        DrainConsole();
        _statusTimer += delta;
        if (_statusTimer >= 30)
        {
            _statusTimer = 0;
            _log?.Info($"Status: players={_net.World.Players.Count}/{_net.MaxPlayers} ships={_net.World.Ships.Count} tick={_net.World.Tick} frozen={_net.World.WorldFrozen}");
        }
    }

    private void StartConsoleThread()
    {
        _consoleThread = new Thread(() =>
        {
            try
            {
                while (!_stopping)
                {
                    string? line = Console.ReadLine();
                    if (line == null) { Thread.Sleep(200); continue; }
                    lock (_console) _console.Enqueue(line.Trim());
                }
            }
            catch { }
        }) { IsBackground = true, Name = "server-console" };
        _consoleThread.Start();
    }

    private void DrainConsole()
    {
        while (true)
        {
            string? cmd;
            lock (_console) { if (_console.Count == 0) break; cmd = _console.Dequeue(); }
            HandleCommand(cmd);
        }
    }

    private void HandleCommand(string cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return;
        var parts = cmd.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        string name = parts[0].ToLowerInvariant();
        string arg = parts.Length > 1 ? parts[1].Trim() : "";
        switch (name)
        {
            case "help":
                _log?.Info("Commands: status, players, kick <name|peerId>, save, backup, announce <msg>, maintenance <on|off>, shutdown");
                break;
            case "status":
                _log?.Info($"Server '{_config.ServerName}' world={_config.WorldId} players={_net.World.Players.Count}/{_net.MaxPlayers} ships={_net.World.Ships.Count} tick={_net.World.Tick} time={_net.World.WorldTime:F1}s");
                break;
            case "players":
                foreach (var p in _net.World.Players.Values)
                    _log?.Info($"- {p.Name} id={p.Id} peer={p.PeerId} role={p.Role} connected={p.Connected} ship={p.ActiveShipId}");
                if (_net.World.Players.Count == 0) _log?.Info("(no players)");
                break;
            case "save":
                _net.Persistence.SaveNow("Console save");
                _log?.Info("Save requested.");
                break;
            case "backup":
                _net.Persistence.SaveNow("Console backup");
                _log?.Info("Backup/save snapshot created.");
                break;
            case "kick":
                if (long.TryParse(arg, out var peerId))
                {
                    Multiplayer.MultiplayerPeer?.DisconnectPeer((int)peerId);
                    _net.World.DisconnectPeer(peerId);
                    _log?.Info($"Kicked peer {peerId}");
                }
                else
                {
                    var player = _net.World.Players.Values.FirstOrDefault(p => p.Name.Equals(arg, StringComparison.OrdinalIgnoreCase));
                    if (player != null) { Multiplayer.MultiplayerPeer?.DisconnectPeer((int)player.PeerId); _net.World.DisconnectPeer(player.PeerId); _log?.Info($"Kicked {player.Name}"); }
                    else _log?.Warn($"Player not found: {arg}");
                }
                break;
            case "announce":
                _log?.Info($"[ANNOUNCE] {arg}");
                _net.Events.Publish($"ServerAnnounce:{arg}");
                break;
            case "maintenance":
                _config.MaintenanceMode = arg.Equals("on", StringComparison.OrdinalIgnoreCase) || arg == "1";
                _net.MaintenanceMode = _config.MaintenanceMode;
                _log?.Info($"Maintenance mode: {_config.MaintenanceMode}");
                break;
            case "shutdown":
            case "stop":
            case "quit":
            case "exit":
                Shutdown();
                break;
            default:
                _log?.Warn($"Unknown command '{name}'. Type 'help'.");
                break;
        }
    }

    private void Shutdown()
    {
        if (_stopping) return;
        _stopping = true;
        _log?.Info("Shutting down: saving world...");
        try { _net.Persistence.SaveNow("Server shutdown"); } catch (Exception ex) { _log?.Error($"Save on shutdown failed: {ex.Message}"); }
        _net.StopSession();
        _log?.Info("Server stopped.");
        _log?.Dispose();
        GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            _log?.Warn("Close requested; saving world.");
            try { _net?.Persistence.SaveNow("Server close"); } catch { }
        }
    }

    private static string ResolvePath(string path)
    {
        if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
    }
}

