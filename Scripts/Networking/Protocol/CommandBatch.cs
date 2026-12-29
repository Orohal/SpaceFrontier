using SpaceFrontier.Core;

namespace SpaceFrontier.Networking.Protocol;

/// <summary>
/// Merges all player commands received between two fixed simulation ticks.
/// Latest movement wins, while one-shot actions (avatar toggle, fire) are OR-preserved
/// so a single-frame key press is never lost at frame rates above the tick rate.
/// </summary>
public static class CommandBatch
{
    public static Dictionary<EntityId, PlayerCommand> Merge(IEnumerable<(EntityId PlayerId, PlayerCommand Command)> incoming)
    {
        var result = new Dictionary<EntityId, PlayerCommand>();
        foreach (var (playerId, command) in incoming)
        {
            if (result.TryGetValue(playerId, out var latest))
            {
                // Carry one-shot flags forward onto the newest command.
                command.ToggleAvatar |= latest.ToggleAvatar;
                command.Fire |= latest.Fire;
            }
            result[playerId] = command;
        }
        return result;
    }
}
