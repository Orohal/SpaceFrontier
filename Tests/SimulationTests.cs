using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class SimulationTests
{
    [Fact]
    public void Lobby_AcceptsExactlyTenPlayers_IncludingHost()
    {
        var world = new SimulationWorld();
        var tokens = new List<Guid>();
        for (int i = 0; i < SimulationWorld.MaxPlayers; i++)
        {
            var token = Guid.NewGuid();
            tokens.Add(token);
            var res = world.TryJoin(i + 1, $"Spieler{i + 1}", token);
            Assert.True(res.Accepted, res.Reason);
        }
        Assert.Equal(10, world.Players.Count);
        Assert.Equal(1, world.Players.Values.Count(p => p.Role == Role.StationCommander));

        var overflow = world.TryJoin(11, "Elfter", Guid.NewGuid());
        Assert.False(overflow.Accepted);
        Assert.Contains("10", overflow.Reason);
    }

    [Fact]
    public void Reconnect_UsesStableIdentityAndRestoresShip()
    {
        var world = new SimulationWorld();
        var token = Guid.NewGuid();
        var first = world.TryJoin(7, "Pilot", token);
        Assert.True(first.Accepted);
        var playerId = EntityId.Parse(first.PlayerId);
        var shipId = world.Players[playerId].ActiveShipId;

        world.DisconnectPeer(7);
        Assert.False(world.Players[playerId].Connected);
        Assert.True(world.Ships.ContainsKey(shipId));

        var rejoin = world.TryJoin(99, "Pilot", token);
        Assert.True(rejoin.Accepted);
        Assert.Equal(playerId, EntityId.Parse(rejoin.PlayerId));
        Assert.True(world.Players[playerId].Connected);
        Assert.Equal(99, world.Players[playerId].PeerId);
        Assert.Equal(shipId, world.Players[playerId].ActiveShipId);
    }

    [Fact]
    public void Validation_ClampsAndRejectsMaliciousClientInput()
    {
        var excessive = new PlayerCommand { Thrust = 999f, Strafe = new Vector3(50f, -50f, 50f), Rotation = new Vector3(2f, 0f, 0f) };
        var clean = excessive.Validate();
        Assert.Equal(1f, clean.Thrust);
        Assert.True(clean.Strafe.Length() <= 1.001f);
        Assert.Equal(1f, clean.Rotation.X);

        var nanCommand = new PlayerCommand { Thrust = 1f, Rotation = new Vector3(float.NaN, 0f, 0f) };
        Assert.Equal(PlayerCommand.Empty, nanCommand.Validate());

        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Host", Guid.NewGuid());
        var pid = EntityId.Parse(join.PlayerId);
        var ship = world.Ships[world.Players[pid].ActiveShipId];
        var before = ship.Position;
        world.Step(SimulationWorld.FixedTickSeconds, new Dictionary<EntityId, PlayerCommand>
        {
            [pid] = new PlayerCommand { Sequence = 1, Thrust = 1f }
        });
        Assert.True(ship.Position.Z < before.Z, "Schub vorwärts muss entlang -Z beschleunigen");
        Assert.True(ship.Velocity.Length() > 0f);

        // Replayed / out-of-order sequence must be ignored.
        var speedAfterFirst = ship.Velocity.Length();
        world.Step(SimulationWorld.FixedTickSeconds, new Dictionary<EntityId, PlayerCommand>
        {
            [pid] = new PlayerCommand { Sequence = 1, Thrust = 1f }
        });
        Assert.True(ship.Velocity.Length() <= speedAfterFirst * 1.1f);
    }

    [Fact]
    public void Combat_HostResolvesFireDamageAndDestroyedShip()
    {
        var world = new SimulationWorld();
        world.TryJoin(1, "Host", Guid.NewGuid());
        var attacker = world.SpawnShip(EntityId.New(), ShipDefinition.Fighter.Id,
            Vector3.Zero, "ashen_syndicate", false, true, "Angreifer");
        var victim = world.SpawnShip(EntityId.New(), ShipDefinition.Fighter.Id,
            new Vector3(0f, 0f, -60f), "player_shared", false, true, "Ziel");

        Vector3 dir = Vector3.Normalize(victim.Position - attacker.Position);
        attacker.Orientation = SpaceMath.FromEulerDegrees(0f, 0f, 0f);
        var cmd = new PlayerCommand { Sequence = 1, Fire = true, TargetId = victim.Id };
        world.Ai.SetBehavior(attacker.Id, SpaceFrontier.AI.AiBehavior.Retreat); // disable AI interference
        var resolver = world.Combat;
        var proj = resolver.TryFire(attacker, victim.Id, world.Ships);
        Assert.NotNull(proj);

        float initialShield = victim.Shield;
        for (int i = 0; i < 40 && victim.Alive; i++)
        {
            resolver.Update(0.05f, world.Ships, new List<string>());
            if (victim.Alive && attacker.WeaponCooldown <= 0f)
                resolver.TryFire(attacker, victim.Id, world.Ships);
            attacker.WeaponCooldown = 0f;
        }
        Assert.True(victim.Shield < initialShield || !victim.Alive, "Schild oder Hülle muss Schaden nehmen");
        Assert.False(victim.Alive, "Zielschiff muss nach wiederholtem Beschuss zerstört werden");
        Assert.Contains(world.Combat.Explosions, e => e.Radius > 0f);
    }

    [Fact]
    public void OfflineHost_FreezesWorldAndStopsSimulation()
    {
        var world = new SimulationWorld();
        world.TryJoin(1, "Host", Guid.NewGuid());
        world.Freeze();
        long tick = world.Tick;
        int alloy = world.Resources.Alloy;
        world.Step(1f, new Dictionary<EntityId, PlayerCommand>());
        Assert.Equal(tick, world.Tick);
        Assert.Equal(alloy, world.Resources.Alloy);
        Assert.False(world.TryJoin(2, "Spät", Guid.NewGuid()).Accepted);
    }

    [Fact]
    public void StableEntityIds_AllowHostMigrationWithoutPeerDependency()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(42, "Alter Host", Guid.NewGuid());
        var snapshot = world.CreateSnapshot();
        var newWorld = new SimulationWorld();
        newWorld.Restore(snapshot);
        Assert.Contains(EntityId.Parse(join.PlayerId), newWorld.Players.Keys);
        Assert.All(newWorld.Players.Values, p => Assert.NotEqual(Guid.Empty, p.Id.Value));
        Assert.Equal(snapshot.Station.Modules.Count, newWorld.Station.Modules.Count);
    }

    [Fact]
    public void PlayerShip_RespawnsAfterDestruction()
    {
        var world = new SimulationWorld();
        var join = world.TryJoin(1, "Host", Guid.NewGuid());
        var playerId = EntityId.Parse(join.PlayerId);
        var ship = world.GetPlayerShip(playerId)!;

        ship.Hull = 0f;
        Assert.False(ship.Alive);

        world.Step(0.05f, new Dictionary<EntityId, PlayerCommand>());

        Assert.NotEqual(ship.Id, world.Players[playerId].ActiveShipId);
        Assert.True(world.GetPlayerShip(playerId)!.Alive);
        Assert.DoesNotContain(world.Ships.Values, s => s.Id == ship.Id);
    }

}
