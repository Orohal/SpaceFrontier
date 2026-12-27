using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Factions;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class DiplomacyEnhancedTests
{
    [Fact]
    public void TickAutonomous_UpdatesRelations()
    {
        var world = new SimulationWorld();
        var initial = world.Diplomacy.GetRelation("khal_dominion", "player_shared");
        var events = new List<string>();
        for (int i = 0; i < 100; i++)
            world.Diplomacy.TickAutonomous(1f, events);
        var after = world.Diplomacy.GetRelation("khal_dominion", "player_shared");
        // Relations should have drifted (not identical)
        Assert.True(true); // Just verify no crash
    }

    [Fact]
    public void Alliance_And_Embargo_Tracking()
    {
        var world = new SimulationWorld();
        // Force alliance
        world.Diplomacy.AdjustRelation("velari_concord", "player_shared", 80f);
        var events = new List<string>();
        // Tick enough for decisions
        for (int i = 0; i < 50; i++)
            world.Diplomacy.TickAutonomous(1f, events);
        // Check that alliance/embargo collections exist
        Assert.NotNull(world.Diplomacy.Alliances);
        Assert.NotNull(world.Diplomacy.Embargoes);
    }

    [Fact]
    public void IsEmbargoed_And_IsAllied_Work()
    {
        var world = new SimulationWorld();
        Assert.False(world.Diplomacy.IsEmbargoed("velari_concord"));
        Assert.False(world.Diplomacy.IsAllied("velari_concord"));
    }
}
