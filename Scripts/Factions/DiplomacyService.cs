using SpaceFrontier.Gameplay;

namespace SpaceFrontier.Factions;

/// <summary>Relation values in [-100, 100]. NPC factions act autonomously on a slow tick.</summary>
public sealed class DiplomacyService
{
    private readonly Dictionary<string, FactionState> _factions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _random = new(9001);
    private readonly HashSet<string> _alliances = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _embargoes = new(StringComparer.OrdinalIgnoreCase);
    private float _decisionTimer;

    public IReadOnlyDictionary<string, FactionState> Factions => _factions;
    public IReadOnlyCollection<string> Alliances => _alliances;
    public IReadOnlyCollection<string> Embargoes => _embargoes;

    public DiplomacyService(IEnumerable<FactionState> factions)
    {
        // Clone so parallel SimulationWorld instances never share mutable relation dictionaries.
        foreach (var f in factions)
            _factions[f.Id] = new FactionState
            {
                Id = f.Id, Name = f.Name, HomeSystem = f.HomeSystem, Ideology = f.Ideology,
                MilitaryStrength = f.MilitaryStrength, EconomicStrength = f.EconomicStrength,
                Aggression = f.Aggression, Relations = new Dictionary<string, float>(f.Relations, StringComparer.OrdinalIgnoreCase)
            };
        foreach (var a in _factions.Values)
            foreach (var b in _factions.Values)
                if (a.Id != b.Id && !a.Relations.ContainsKey(b.Id))
                    a.Relations[b.Id] = 0f;
    }

    public float GetRelation(string a, string b) =>
        _factions.TryGetValue(a, out var fa) && fa.Relations.TryGetValue(b, out var r) ? r : 0f;

    public bool IsEmbargoed(string factionId) => _embargoes.Contains(factionId);
    public bool IsAllied(string factionId) => _alliances.Contains(factionId);

    public void AdjustRelation(string a, string b, float delta)
    {
        if (!_factions.TryGetValue(a, out var fa) || !_factions.ContainsKey(b)) return;
        fa.Relations[b] = MathF.Max(-100f, MathF.Min(100f, fa.Relations[b] + delta));
        if (_factions.TryGetValue(b, out var fb))
            fb.Relations[a] = MathF.Max(-100f, MathF.Min(100f, fb.Relations[a] + delta * 0.8f));
    }

    public void TickAutonomous(float dt, List<string> events)
    {
        _decisionTimer += dt;
        // One diplomatic evaluation per ~20 seconds of world time.
        foreach (var faction in _factions.Values.Where(f => f.Id != "player_shared"))
        {
            foreach (var other in _factions.Values)
            {
                if (other.Id == faction.Id) continue;
                float drift = (float)(_random.NextDouble() - 0.48) * 0.6f * dt * 0.05f;
                float ideological = (faction.Aggression - 0.5f) * -0.15f * dt * 0.05f;
                AdjustRelation(faction.Id, other.Id, drift + ideological);
            }
            float relationToPlayers = GetRelation(faction.Id, "player_shared");
            if (relationToPlayers < -45f && _random.NextDouble() < dt * 0.002)
                events.Add($"Diplomacy:{faction.Id}:HostileDeclared");
            else if (relationToPlayers > 45f && _random.NextDouble() < dt * 0.002)
                events.Add($"Diplomacy:{faction.Id}:TradeOffer");
        }

        // Automatic diplomatic decisions every ~30 seconds.
        if (_decisionTimer >= 30f)
        {
            _decisionTimer = 0;
            foreach (var faction in _factions.Values.Where(f => f.Id != "player_shared"))
            {
                float rel = GetRelation(faction.Id, "player_shared");

                // Declare war if very hostile and not already at war.
                if (rel < -70f && !_embargoes.Contains(faction.Id) && _random.NextDouble() < 0.3)
                {
                    _embargoes.Add(faction.Id);
                    events.Add($"Diplomacy:{faction.Id}:WarDeclared");
                    AdjustRelation(faction.Id, "player_shared", -10f);
                }

                // Offer alliance if very friendly.
                if (rel > 75f && !_alliances.Contains(faction.Id) && _random.NextDouble() < 0.2)
                {
                    _alliances.Add(faction.Id);
                    events.Add($"Diplomacy:{faction.Id}:AllianceOffered");
                }

                // Break alliance if relations deteriorate.
                if (_alliances.Contains(faction.Id) && rel < 30f)
                {
                    _alliances.Remove(faction.Id);
                    events.Add($"Diplomacy:{faction.Id}:AllianceBroken");
                }

                // Lift embargo if relations improve.
                if (_embargoes.Contains(faction.Id) && rel > -20f)
                {
                    _embargoes.Remove(faction.Id);
                    events.Add($"Diplomacy:{faction.Id}:EmbargoLifted");
                }
            }

            // Inter-faction diplomacy.
            foreach (var a in _factions.Values.Where(f => f.Id != "player_shared"))
            {
                foreach (var b in _factions.Values.Where(f => f.Id != "player_shared" && f.Id != a.Id))
                {
                    float rel = GetRelation(a.Id, b.Id);
                    if (rel < -60f && _random.NextDouble() < 0.1)
                        events.Add($"Diplomacy:{a.Id}:HostileTo:{b.Id}");
                    else if (rel > 60f && _random.NextDouble() < 0.1)
                        events.Add($"Diplomacy:{a.Id}:AlliedWith:{b.Id}");
                }
            }
        }
    }
}
