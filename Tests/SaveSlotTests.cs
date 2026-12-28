using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Persistence;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class SaveSlotTests
{
    [Fact]
    public void SaveSlots_AreIndependent()
    {
        string dir = Path.Combine(Path.GetTempPath(), "slots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string basePath = Path.Combine(dir, "world.sqlite");

            using (var db1 = new WorldDatabase(basePath, 1))
            {
                db1.InitializeEmpty();
                var w = new SimulationWorld();
                for (int i = 0; i < 10; i++) w.Step(0.05f, new Dictionary<EntityId, SpaceFrontier.Networking.Protocol.PlayerCommand>());
                db1.Save(w.CreateSnapshot());
            }
            using (var db2 = new WorldDatabase(basePath, 2))
            {
                db2.InitializeEmpty();
                var w = new SimulationWorld();
                for (int i = 0; i < 50; i++) w.Step(0.05f, new Dictionary<EntityId, SpaceFrontier.Networking.Protocol.PlayerCommand>());
                db2.Save(w.CreateSnapshot());
            }

            using (var db1 = new WorldDatabase(basePath, 1))
            {
                Assert.True(db1.TryLoad(out var s1));
                Assert.Equal(10, s1!.Tick);
            }
            using (var db2 = new WorldDatabase(basePath, 2))
            {
                Assert.True(db2.TryLoad(out var s2));
                Assert.Equal(50, s2!.Tick);
            }

            using (var db3 = new WorldDatabase(basePath, 3))
            {
                Assert.False(db3.Exists);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SlotProperty_ReturnsClampedValue()
    {
        string dir = Path.Combine(Path.GetTempPath(), "slots2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string basePath = Path.Combine(dir, "world.sqlite");
            using (var db = new WorldDatabase(basePath, 0))
                Assert.Equal(1, db.Slot);
            using (var db = new WorldDatabase(basePath, 7))
                Assert.Equal(5, db.Slot);
            using (var db = new WorldDatabase(basePath, 3))
                Assert.Equal(3, db.Slot);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
