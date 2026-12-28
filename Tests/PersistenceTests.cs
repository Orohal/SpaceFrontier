using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string _dir;

    public PersistenceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "sf-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void SaveAndRestore_PreservesWorldPlayersModulesAndResources()
    {
        string path = Path.Combine(_dir, "world.sqlite");
        using var db = new SpaceFrontier.Persistence.WorldDatabase(path);
        db.InitializeEmpty();

        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Kommandant", Guid.NewGuid()).PlayerId);
        var pilot = EntityId.Parse(world.TryJoin(2, "Pilot", Guid.NewGuid()).PlayerId);
        world.Permissions.SetRole(pilot, Role.Engineer);
        Assert.True(world.TryBuildModule(host, ModuleType.Storage, "persist-op-1", out _));
        for (int i = 0; i < 50; i++) world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>());

        var snapshot = world.CreateSnapshot();
        db.Save(snapshot);
        db.Save(snapshot); // second save creates a backup of the previous valid state

        Assert.True(db.TryLoad(out var loaded));
        Assert.NotNull(loaded);
        Assert.Equal(snapshot.Tick, loaded.Tick);
        Assert.Equal(2, loaded.Players.Count);
        Assert.Equal(Role.Engineer, loaded.Players.Single(p => p.Id == pilot).Role);
        Assert.Equal(snapshot.Resources.Alloy, loaded.Resources.Alloy);
        Assert.Equal(snapshot.Station.Modules.Count, loaded.Station.Modules.Count);
        Assert.Contains("persist-op-1", loaded.CompletedOperations);

        var restoredWorld = new SimulationWorld();
        restoredWorld.Restore(loaded);
        Assert.Equal(world.Tick, restoredWorld.Tick);
        Assert.Equal(world.Resources.Alloy, restoredWorld.Resources.Alloy);
        Assert.True(restoredWorld.Players.ContainsKey(host));
        Assert.NotEmpty(db.ListBackups());

        var backup = db.ListBackups()[0];
        var backupWorld = db.LoadBackup(backup);
        Assert.Equal(snapshot.Tick, backupWorld.Tick);
    }

    [Fact]
    public void CorruptDatabase_IsDetectedAndRejected()
    {
        string path = Path.Combine(_dir, "corrupt.sqlite");
        using var db = new SpaceFrontier.Persistence.WorldDatabase(path);
        db.InitializeEmpty();
        db.Save(new SimulationWorld().CreateSnapshot());

        // Corrupt the actual database file (slot-based path).
        string actualPath = db.DatabasePath;
        using (var fs = new FileStream(actualPath, FileMode.Open, FileAccess.Write, FileShare.None))
        {
            fs.Write(new byte[64], 0, 64);
            fs.Flush(flushToDisk: true);
        }

        using var checker = new SpaceFrontier.Persistence.WorldDatabase(path);
        Assert.False(checker.TryLoad(out var snap));
        Assert.Null(snap);
    }
}
