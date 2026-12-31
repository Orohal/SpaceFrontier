using SpaceFrontier.Core;
using SpaceFrontier.Permissions;

namespace SpaceFrontier.Gameplay;

public sealed class PlayerState
{
    public EntityId Id { get; init; } = EntityId.New();
    public string Name { get; set; } = "Spieler";
    public long PeerId { get; set; }
    public Role Role { get; set; } = Role.CrewMember;
    public EntityId ActiveShipId { get; set; }
    /// <summary>True when the player controls the 1.80 m avatar inside the ship instead of piloting.</summary>
    public bool AvatarActive { get; set; }
    /// <summary>True when the player's ship is docked at a station; avatar then walks the station interior.</summary>
    public bool Docked { get; set; }
    public SpaceFrontier.Stations.HqZone HqZone { get; set; } = SpaceFrontier.Stations.HqZone.LandingBay;
    public System.Numerics.Vector3 AvatarPosition { get; set; }
    public System.Numerics.Quaternion AvatarOrientation { get; set; } = System.Numerics.Quaternion.Identity;
    /// <summary>Free-look pitch in degrees (-60 down .. +60 up).</summary>
    public float AvatarPitch { get; set; }
    public bool HasAvatar { get; set; } = true;
    public int Kills { get; set; }
    public int MissionsCompleted { get; set; }
    public Guid ReconnectToken { get; set; } = Guid.NewGuid();
    public DateTimeOffset LastSeen { get; set; } = DateTimeOffset.UtcNow;
    public bool Connected { get; set; } = true;
}
