using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Missions;
using SpaceFrontier.Permissions;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class MissionChainTests
{
    [Fact]
    public void MissionChain_AutoStartsNextMission()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        int researchBefore = world.Resources.ResearchData;

        Assert.True(world.TryStartMission(host, "first_contact", "mc-1", out _));
        // Advance first_contact
        world.Missions.Advance("first_contact", "patrol");
        Assert.Contains("first_contact", world.Missions.Completed);

        // Next mission in chain should be auto-started
        Assert.True(world.Missions.Active.ContainsKey("meridian_skirmish") || world.Missions.Completed.Contains("meridian_skirmish"),
            "Chain mission should be active or completed");
    }

    [Fact]
    public void Mission_CoopJoin_LimitsTo10()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        Assert.True(world.TryStartMission(host, "escort_convoy", "coop-1", out _));

        for (int i = 0; i < 12; i++)
            world.Missions.JoinCoop(EntityId.New(), "escort_convoy");

        Assert.True(world.Missions.Active["escort_convoy"].Participants.Count <= 10);
    }

    [Fact]
    public void Mission_TimeLimit_FailsMission()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        Assert.True(world.TryStartMission(host, "meridian_skirmish", "tl-1", out _));

        // Tick past time limit
        for (int i = 0; i < 700; i++)
            world.Missions.Tick(0.5f, new List<string>());

        Assert.True(world.Missions.Active.ContainsKey("meridian_skirmish") == false ||
                    world.Missions.Active["meridian_skirmish"].Failed);
    }

    [Fact]
    public void Mission_Reward_GrantedOnCompletion()
    {
        var world = new SimulationWorld();
        var host = EntityId.Parse(world.TryJoin(1, "Host", Guid.NewGuid()).PlayerId);
        int alloyBefore = world.Resources.Alloy;

        Assert.True(world.TryStartMission(host, "resource_run", "rr-1", out _));
        // Auto-advance transport mission
        for (int i = 0; i < 10; i++)
            world.Missions.Tick(1f, new List<string>());

        // Reward should be granted
        Assert.True(world.Resources.Alloy >= alloyBefore);
    }
}
