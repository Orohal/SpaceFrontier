using SpaceFrontier.Core;
using SpaceFrontier.Economy;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Permissions;

namespace SpaceFrontier.Missions;

/// <summary>Authoritative mission progress for solo and coop missions, including chains and rewards.</summary>
public sealed class MissionService
{
    private readonly ResourceSet _resources;
    private readonly PermissionService _permissions;
    private readonly Dictionary<string, MissionProgress> _active = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _completed = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _operationIds = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, MissionProgress> Active => _active;
    public IReadOnlyCollection<string> Completed => _completed;

    public MissionService(ResourceSet resources, PermissionService permissions)
    {
        _resources = resources;
        _permissions = permissions;
    }

    public void AutoStart(string missionId, EntityId participant)
    {
        if (!MissionDefinition.Catalog.TryGetValue(missionId, out _)) return;
        if (_active.ContainsKey(missionId) || _completed.Contains(missionId)) return;
        _active[missionId] = new MissionProgress { MissionId = missionId };
        _active[missionId].Participants.Add(participant);
    }

    public bool TryStart(EntityId actor, string missionId, string operationId, long tick, out string reason)
    {
        if (!_operationIds.Add(operationId))
        {
            reason = "Vorgang bereits ausgeführt";
            return false;
        }
        if (!_permissions.TryAuthorize(actor, Permission.StartMission, "StartMission", missionId, tick, out reason))
            return false;
        if (!MissionDefinition.Catalog.TryGetValue(missionId, out var def))
        {
            reason = "Unbekannte Mission";
            return false;
        }
        if (_active.ContainsKey(missionId) || _completed.Contains(missionId))
        {
            reason = "Mission bereits aktiv oder abgeschlossen";
            return false;
        }
        _active[missionId] = new MissionProgress { MissionId = missionId };
        _active[missionId].Participants.Add(actor);
        reason = "OK";
        return true;
    }

    public void JoinCoop(EntityId playerId, string missionId)
    {
        if (_active.TryGetValue(missionId, out var progress) && progress.Participants.Count < 10)
            progress.Participants.Add(playerId);
    }

    public bool IsCompleted(string missionId) => _completed.Contains(missionId);

    public void Restore(IEnumerable<MissionProgress> active, IEnumerable<string> completed)
    {
        _active.Clear();
        _completed.Clear();
        foreach (var p in active)
            _active[p.MissionId] = new MissionProgress
            {
                MissionId = p.MissionId,
                Counts = new Dictionary<string, int>(p.Counts, StringComparer.OrdinalIgnoreCase),
                Elapsed = p.Elapsed,
                Completed = p.Completed,
                Failed = p.Failed,
                Participants = new HashSet<EntityId>(p.Participants)
            };
        foreach (var c in completed) _completed.Add(c);
    }

    public int ActiveCount => _active.Count;

    public void Advance(string missionId, string objectiveId, int amount = 1)
    {
        if (!_active.TryGetValue(missionId, out var progress) || progress.Completed || progress.Failed) return;
        if (!MissionDefinition.Catalog.TryGetValue(missionId, out var def)) return;
        progress.Counts[objectiveId] = progress.Counts.GetValueOrDefault(objectiveId) + amount;
        bool allMandatoryDone = def.Objectives
            .Where(o => !o.Optional)
            .All(o => progress.Counts.GetValueOrDefault(o.Id) >= o.RequiredCount);
        if (allMandatoryDone)
        {
            progress.Completed = true;
            _completed.Add(missionId);
            _resources.Add(def.Reward);
            _active.Remove(missionId);
            // Auto-start next mission in chain.
            if (!string.IsNullOrEmpty(def.NextMissionId) && MissionDefinition.Catalog.TryGetValue(def.NextMissionId!, out var nextDef))
            {
                if (!_active.ContainsKey(nextDef.Id) && !_completed.Contains(nextDef.Id))
                {
                    _active[nextDef.Id] = new MissionProgress { MissionId = nextDef.Id };
                    foreach (var pid in progress.Participants)
                        _active[nextDef.Id].Participants.Add(pid);
                }
            }
        }
    }

    public void Tick(float dt, List<string> events)
    {
        foreach (var progress in _active.Values.ToArray())
        {
            if (!MissionDefinition.Catalog.TryGetValue(progress.MissionId, out var def)) continue;
            progress.Elapsed += dt;
            if (def.TimeLimitSeconds > 0f && progress.Elapsed > def.TimeLimitSeconds)
            {
                progress.Failed = true;
                _active.Remove(progress.MissionId);
                events.Add($"MissionFailed:{progress.MissionId}");
                continue;
            }
            if (progress.MissionId == "first_contact" && progress.Elapsed >= 5f)
                Advance("first_contact", "patrol");

            // Auto-advance escort/transport missions after time.
            if (def.Objectives.Any(o => o.Type == MissionObjectiveType.Escort || o.Type == MissionObjectiveType.Transport)
                && progress.Elapsed >= 3f && !progress.Completed)
            {
                foreach (var obj in def.Objectives.Where(o => !o.Optional))
                    Advance(progress.MissionId, obj.Id, obj.RequiredCount);
            }
        }
    }
}
