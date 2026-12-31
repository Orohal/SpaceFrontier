using System.Numerics;
using SpaceFrontier.Combat;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Missions;
using SpaceFrontier.Permissions;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Networking.Protocol;

/// <summary>
/// Serializable authoritative world state. Used for both host->client replication and SQLite storage.
/// Player IDs are stable Guids, so a new host can adopt the world without peer-ID dependency.
/// </summary>
public sealed class WorldSnapshot
{
    public int SchemaVersion { get; set; } = 1;
    public long Tick { get; set; }
    public double WorldTime { get; set; }
    public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool WorldFrozen { get; set; }
    public StationState Station { get; set; } = new();
    public Economy.ResourceSet Resources { get; set; } = new();
    public List<PlayerState> Players { get; set; } = [];
    public List<ShipState> Ships { get; set; } = [];
    public List<ProjectileState> Projectiles { get; set; } = [];
    public List<ExplosionState> Explosions { get; set; } = [];
    public Dictionary<string, float> Technologies { get; set; } = [];
    public Dictionary<string, float> Relations { get; set; } = [];
    public List<MissionProgress> Missions { get; set; } = [];
    public List<string> CompletedMissions { get; set; } = [];
    public List<AuditEntry> AuditLog { get; set; } = [];
    public List<string> Events { get; set; } = [];
    public List<string> CompletedOperations { get; set; } = [];
}

/// <summary>Replicated avatar state for a player inside a ship.</summary>
public sealed record AvatarState(
    EntityId PlayerId,
    Vector3 Position,
    Quaternion Orientation,
    bool Active,
    bool HasAvatar,
    float Pitch = 0f);

/// <summary>Compact delta for replication: only changed entities plus station/resources revision.</summary>
public sealed record WorldDelta(
    long Tick,
    double WorldTime,
    int ResourcesHash,
    List<ShipState> ChangedShips,
    List<EntityId> RemovedShips,
    List<ProjectileState> Projectiles,
    List<ExplosionState> Explosions,
    List<string> Events,
    List<AvatarState>? Avatars = null);
