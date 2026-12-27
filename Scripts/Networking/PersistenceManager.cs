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

    public void SaveNow(string reason)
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
            GD.PrintErr($"Speichern fehlgeschlagen ({reason}): {ex.Message}");
            net.SetStatus($"Speicherfehler: {ex.Message}");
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
