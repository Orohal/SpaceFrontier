using System.Numerics;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Networking.Protocol;

namespace SpaceFrontier.Networking.Sync;

/// <summary>
/// Sends only entities inside a client's relevance radius to limit bandwidth with 10 players.
/// Station, shared resources and player-owned ships are always relevant.
/// </summary>
public sealed class RelevanceFilter
{
    public float DefaultRadius { get; set; } = 1800f;

    public WorldDelta Filter(WorldDelta delta, SimulationWorld world, EntityId viewerPlayerId)
    {
        var player = world.Players.GetValueOrDefault(viewerPlayerId);
        var viewerShip = player is not null && world.Ships.TryGetValue(player.ActiveShipId, out var s) ? s : null;
        Vector3 origin = viewerShip?.Position ?? Vector3.Zero;
        float radiusSq = DefaultRadius * DefaultRadius;

        var relevantShips = delta.ChangedShips
            .Where(s => s.OwnerId == viewerPlayerId || SpaceMath.DistanceSquared(origin, s.Position) <= radiusSq)
            .ToList();
        var relevantProjectiles = delta.Projectiles
            .Where(p => SpaceMath.DistanceSquared(origin, p.Position) <= radiusSq)
            .ToList();
        var relevantExplosions = delta.Explosions
            .Where(e => SpaceMath.DistanceSquared(origin, e.Position) <= radiusSq)
            .ToList();

        return delta with
        {
            ChangedShips = relevantShips,
            Projectiles = relevantProjectiles,
            Explosions = relevantExplosions
        };
    }
}
