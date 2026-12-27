using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Permissions;

namespace SpaceFrontier.Networking;

/// <summary>UI-facing permission and role queries. All decisions come from the host's PermissionService.</summary>
public partial class PermissionManager : Node
{
    public bool Can(EntityId playerId, Permission permission) =>
        GetParent<NetworkManager>().World.Permissions.Has(playerId, permission, out _);

    public Role? GetRole(EntityId playerId) =>
        GetParent<NetworkManager>().World.Permissions.GetRole(playerId);

    public IReadOnlyList<AuditEntry> AuditLog =>
        GetParent<NetworkManager>().World.Permissions.AuditLog;

    public bool TryChangeRole(EntityId actor, EntityId target, Role newRole, string operationId)
    {
        var world = GetParent<NetworkManager>().World;
        bool authorized = world.Permissions.TryAuthorize(actor, Permission.ManageRoles,
            "ChangeRole", target.ToString(), world.Tick, out _);
        if (!authorized) return false;
        if (world.Players.TryGetValue(target, out var player))
        {
            player.Role = newRole;
            world.Permissions.SetRole(target, newRole);
            return true;
        }
        return false;
    }
}
