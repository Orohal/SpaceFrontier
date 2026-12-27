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
    public int Kills { get; set; }
    public int MissionsCompleted { get; set; }
    public Guid ReconnectToken { get; set; } = Guid.NewGuid();
    public DateTimeOffset LastSeen { get; set; } = DateTimeOffset.UtcNow;
    public bool Connected { get; set; } = true;
}
