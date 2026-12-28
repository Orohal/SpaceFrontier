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
            // Guard against disposed/invalid nodes (e.g. during scene transitions).
            if (!IsInstanceValid(this)) return;
            var net = GetParent<NetworkManager>();
            if (net == null || !IsInstanceValid(net)) return;
            if (!Multiplayer.IsServer() || !net.InSession) return;
            try
            {
                var snapshot = net.World.CreateSnapshot();
                Database.Save(snapshot);
                if (IsInstanceValid(net.Events))
                    net.Events.Publish($"Saved:{reason}");
            }
            catch (ObjectDisposedException ode)
            {
                // Node was disposed between check and access - silently skip.
                GD.PrintErr($"Speichern uebersprungen ({reason}): Objekt freigegeben - {ode.Message}");
            }
            catch (Exception ex)
            {
                string detail = ex.GetType().Name + ": " + ex.Message;
                if (ex.InnerException != null)
                    detail += " -> " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message;
                GD.PrintErr($"Speichern fehlgeschlagen ({reason}): {detail}");
                GD.PrintErr($"Stack: {ex.StackTrace}");
                if (IsInstanceValid(net))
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

    /// <summary>Deletes the current save and all backups, allowing a fresh start.</summary>
    public void DeleteSave()
    {
        try
        {
            if (File.Exists(Database.DatabasePath))
                File.Delete(Database.DatabasePath);
            foreach (var backup in Database.ListBackups())
                File.Delete(backup);
            _database = null;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"Save deletion failed: {ex.Message}");
        }
    }
}
