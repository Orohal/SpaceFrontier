using SpaceFrontier.Core;

namespace SpaceFrontier.Permissions;

/// <summary>
/// Server-side role/permission matrix with individually configurable per-player grants and an audit log.
/// </summary>
public sealed class PermissionService
{
    private static readonly IReadOnlyDictionary<Role, HashSet<Permission>> Defaults = new Dictionary<Role, HashSet<Permission>>
    {
        [Role.StationCommander] = Enum.GetValues<Permission>().ToHashSet(),
        [Role.DeputyCommander] = Enum.GetValues<Permission>().Where(p => p != Permission.ManageRoles).ToHashSet(),
        [Role.Engineer] = [Permission.BuildModule, Permission.SpendResources, Permission.BuildShip, Permission.RepairShip, Permission.DepositResources],
        [Role.Pilot] = [Permission.StartMission, Permission.RepairShip],
        [Role.FleetCommander] = [Permission.BuildShip, Permission.StartMission, Permission.ManageDefense, Permission.RepairShip],
        [Role.Trader] = [Permission.Trade, Permission.DepositResources, Permission.SpendResources],
        [Role.Researcher] = [Permission.Research, Permission.StartMission],
        [Role.CrewMember] = [Permission.DepositResources]
    };

    private readonly Dictionary<EntityId, Role> _roles = [];
    private readonly Dictionary<EntityId, HashSet<Permission>> _grants = [];
    private readonly Dictionary<EntityId, HashSet<Permission>> _denials = [];
    private readonly List<AuditEntry> _audit = [];
    private readonly object _sync = new();

    public IReadOnlyList<AuditEntry> AuditLog { get { lock (_sync) return _audit.ToArray(); } }

    public Role? GetRole(EntityId playerId)
    {
        lock (_sync) return _roles.TryGetValue(playerId, out var r) ? r : null;
    }

    public void SetRole(EntityId playerId, Role role)
    {
        lock (_sync) _roles[playerId] = role;
    }

    public void Grant(EntityId playerId, Permission permission)
    {
        lock (_sync)
        {
            if (!_grants.TryGetValue(playerId, out var set)) _grants[playerId] = set = [];
            set.Add(permission);
            _denials.GetValueOrDefault(playerId)?.Remove(permission);
        }
    }

    public void Deny(EntityId playerId, Permission permission)
    {
        lock (_sync)
        {
            if (!_denials.TryGetValue(playerId, out var set)) _denials[playerId] = set = [];
            set.Add(permission);
            _grants.GetValueOrDefault(playerId)?.Remove(permission);
        }
    }

    public bool Has(EntityId playerId, Permission permission, out string reason)
    {
        lock (_sync)
        {
            if (_denials.TryGetValue(playerId, out var denied) && denied.Contains(permission))
            {
                reason = "explizit verweigert";
                return false;
            }
            if (_grants.TryGetValue(playerId, out var granted) && granted.Contains(permission))
            {
                reason = "individuell gewährt";
                return true;
            }
            if (_roles.TryGetValue(playerId, out var role) && Defaults.TryGetValue(role, out var rolePerms) && rolePerms.Contains(permission))
            {
                reason = role.ToString();
                return true;
            }
            reason = "fehlende Berechtigung";
            return false;
        }
    }

    public bool TryAuthorize(EntityId actor, Permission permission, string action, string target, long tick, out string reason)
    {
        bool allowed = Has(actor, permission, out reason);
        lock (_sync)
            _audit.Add(new AuditEntry(tick, DateTimeOffset.UtcNow, actor.ToString(), action, target, allowed, reason));
        return allowed;
    }
}
