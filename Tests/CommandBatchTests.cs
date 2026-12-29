using SpaceFrontier.Core;
using SpaceFrontier.Networking.Protocol;
using Xunit;

namespace SpaceFrontier.Tests;

public sealed class CommandBatchTests
{
    [Fact]
    public void Merge_PreservesOneShotToggleAndFireAcrossFrames()
    {
        var id = EntityId.New();
        var frames = new (EntityId, PlayerCommand)[]
        {
            (id, new PlayerCommand { Sequence = 1, Thrust = 0.2f }),
            (id, new PlayerCommand { Sequence = 2, Thrust = 1f, ToggleAvatar = true }),
            (id, new PlayerCommand { Sequence = 3, Thrust = 0.5f, Fire = true }),
            (id, new PlayerCommand { Sequence = 4, Thrust = -0.3f })
        };

        var batch = CommandBatch.Merge(frames);

        Assert.Single(batch);
        Assert.Equal(-0.3f, batch[id].Thrust);
        Assert.Equal(4, batch[id].Sequence);
        Assert.True(batch[id].ToggleAvatar, "Einzelnes V-Toggle darf nicht verworfen werden");
        Assert.True(batch[id].Fire, "Einzelner Schuss darf nicht verworfen werden");
    }
}
