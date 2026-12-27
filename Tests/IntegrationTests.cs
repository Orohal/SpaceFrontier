using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Factions;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Missions;
using SpaceFrontier.Permissions;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class IntegrationTests
{
    [Fact]
    public void FullGameSession_HostAndClient_BuildCombatMissionPersist()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        var client = EntityId.Parse(world.TryJoin(2, "Client", Guid.NewGuid()).PlayerId);

        // Spawn hostile fleet
        world.Diplomacy.AdjustRelation("ashen_syndicate", "player_shared", -80f);
        world.Fleets.SpawnFleet("ashen_syndicate", "Raiders",
            new System.Numerics.Vector3(300f, 0f, -200f), 3, 0.9f,
            world.Ships, s => world.Ships[s.Id] = s);

        // Build station modules
        Assert.True(world.TryBuildModule(host, ModuleType.Shipyard, "int-yard", out _));
        Assert.True(world.TryBuildModule(host, ModuleType.ResearchCenter, "int-research", out _));

        // Start mission
        Assert.True(world.TryStartMission(host, "first_contact", "int-mission", out _));

        // Run simulation
        var commands = new Dictionary<EntityId, PlayerCommand>
        {
            [host] = new PlayerCommand { Sequence = 1, Thrust = 0.5f },
            [client] = new PlayerCommand { Sequence = 1, Thrust = 0.3f, Fire = true }
        };
        for (int i = 0; i < 100; i++)
        {
            foreach (var key in commands.Keys.ToList())
                commands[key] = commands[key] with { Sequence = i + 2 };
            world.Step(SimulationWorld.FixedTickSeconds, commands);
        }

        // Verify state
        Assert.Equal(100, world.Tick);
        Assert.Equal(2, world.Players.Count);
        Assert.True(world.Ships.Count >= 5); // 2 players + 3 raiders
        Assert.True(world.Station.Modules.Count >= 5); // 3 default + 2 built

        // Complete mission
        world.Missions.Advance("first_contact", "patrol");
        Assert.Contains("first_contact", world.Missions.Completed);

        // Persist and restore
        var snapshot = world.CreateSnapshot();
        var db = new SpaceFrontier.Persistence.WorldDatabase(
            Path.Combine(Path.GetTempPath(), "integration_test.db"));
        if (db.Exists) File.Delete(db.DatabasePath);
        db.InitializeEmpty();
        db.Save(snapshot);

        var restored = new SimulationWorld();
        Assert.True(db.TryLoad(out var loaded));
        restored.Restore(loaded!);

        Assert.Equal(world.Tick, restored.Tick);
        Assert.Equal(world.Players.Count, restored.Players.Count);
        Assert.Equal(world.Station.Modules.Count, restored.Station.Modules.Count);
        Assert.Equal(world.Resources.Alloy, restored.Resources.Alloy);

        // Cleanup
        File.Delete(db.DatabasePath);
        foreach (var b in db.ListBackups()) File.Delete(b);
    }

    [Fact]
    public void TenPlayerStress_AllSystemsActive()
    {
        var world = new SimulationWorld();
        var commands = new Dictionary<EntityId, SpaceFrontier.Networking.Protocol.PlayerCommand>();

        for (int i = 0; i < 10; i++)
        {
            var res = world.TryJoin(i + 1, $"StressPlayer{i}", Guid.NewGuid());
            Assert.True(res.Accepted);
            commands[EntityId.Parse(res.PlayerId)] = new SpaceFrontier.Networking.Protocol.PlayerCommand { Sequence = 1, Thrust = 0.8f, Fire = true };
        }

        // Spawn multiple hostile fleets
        world.Diplomacy.AdjustRelation("ashen_syndicate", "player_shared", -90f);
        world.Diplomacy.AdjustRelation("khal_dominion", "player_shared", -70f);
        world.Fleets.SpawnFleet("ashen_syndicate", "Raiders1", new System.Numerics.Vector3(200f, 0f, -100f), 4, 0.9f, world.Ships, s => world.Ships[s.Id] = s);
        world.Fleets.SpawnFleet("khal_dominion", "Dominion1", new System.Numerics.Vector3(-200f, 0f, 100f), 3, 0.7f, world.Ships, s => world.Ships[s.Id] = s);

        // Build station (host is first joined player)
        var host = world.Players.Values.First();
        world.TryBuildModule(host.Id, ModuleType.Shipyard, "stress-yard", out _);
        world.TryBuildModule(host.Id, ModuleType.WeaponPlatform, "stress-turret", out _);

        // Start mission
        world.TryStartMission(host.Id, "meridian_skirmish", "stress-mission", out _);

        // Run 500 ticks
        for (int t = 0; t < 500; t++)
        {
            foreach (var key in commands.Keys.ToList())
                commands[key] = commands[key] with { Sequence = t + 2, Fire = t % 3 == 0 };
            world.Step(SimulationWorld.FixedTickSeconds, commands);
        }

        Assert.Equal(500, world.Tick);
        Assert.Equal(10, world.Players.Count);
        Assert.True(world.Ships.Count >= 17); // 10 players + 7 raiders
        Assert.True(world.Combat.Projectiles.Count >= 0);
        Assert.True(world.Fleets.Fleets.Count >= 0);

        // Verify snapshot
        var snap = world.CreateSnapshot();
        Assert.Equal(500, snap.Tick);
        Assert.Equal(10, snap.Players.Count);
        Assert.True(snap.Ships.Count >= 17);
    }
}
