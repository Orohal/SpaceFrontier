using Godot;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Persistence;

namespace SpaceFrontier.Networking;

/// <summary>Host-only autosave / snapshot / restore facade over SQLite.</summary>
public partial class PersistenceManager : Node
{
    private WorldDatabase? _database;
    private string? _configuredPath;
    public WorldDatabase Database => _database ??= CreateDatabase();

    public string SaveDirectory => _configuredPath != null
        ? Path.GetDirectoryName(_configuredPath)!
        : ProjectSettings.GlobalizePath("user://Saves");

    public void Configure(string databasePath)
    {
        _configuredPath = Path.GetFullPath(databasePath);
        _database = null;
    }

    private WorldDatabase CreateDatabase()
    {
        string path = _configuredPath ?? Path.Combine(ProjectSettings.GlobalizePath("user://Saves"), "world.sqlite");
        var db = new WorldDatabase(path);
        if (!db.Exists) db.InitializeEmpty();
        return db;
    }

    public bool TryLoadAndRestore(SimulationWorld world)
    {
        if (!Database.TryLoad(out var snapshot) || snapshot is null) return false;
        world.Restore(snapshot);
        GD.Print($"Spielstand geladen: Tick={snapshot.Tick}, Spieler={snapshot.Players.Count}, Module={snapshot.Station.Modules.Count}");
        return true;
    }

    private readonly object _saveLock = new();

    public void SaveNow(string reason)
    {
        if (!Monitor.TryEnter(_saveLock)) return;
        try
        {
            var net = GetParent<NetworkManager>();
            if (!Multiplayer.IsServer() || !net.InSession) return;
            try
            {
                Database.Save(net.World.CreateSnapshot());
                net.Events.Publish($"Saved:{reason}");
            }
            catch (Exception ex)
            {
                string detail = ex.GetType().Name + ": " + ex.Message;
                if (ex.InnerException != null)
                    detail += " -> " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message;
                GD.PrintErr($"Speichern fehlgeschlagen ({reason}): {detail}");
                GD.PrintErr($"Stack: {ex.StackTrace}");
                net.SetStatus($"Speicherfehler: {detail}");
            }
        }
        finally
        {
            Monitor.Exit(_saveLock);
        }
    }

    public bool RestoreLatestBackup(SimulationWorld world)
    {
        var backups = Database.ListBackups();
        if (backups.Count == 0) return false;
        Database.RestoreFromBackup(backups[0]);
        return TryLoadAndRestore(world);
    }
}
