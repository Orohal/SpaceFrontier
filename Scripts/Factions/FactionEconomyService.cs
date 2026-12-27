using System.Numerics;

namespace SpaceFrontier.Factions;

/// <summary>Represents an active trade route between two factions.</summary>
public sealed class TradeRoute
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string FromFaction { get; init; } = "";
    public string ToFaction { get; init; } = "";
    public string Resource { get; init; } = "alloy";
    public float VolumePerMinute { get; set; } = 10f;
    public float Profitability { get; set; } = 1f;
    public bool Active { get; set; } = true;
    public DateTimeOffset Established { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Manages faction trade routes, economic decisions, and diplomatic actions.</summary>
public sealed class FactionEconomyService
{
    private readonly DiplomacyService _diplomacy;
    private readonly Dictionary<string, TradeRoute> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _random = new(5555);
    private float _tickTimer;

    public IReadOnlyDictionary<string, TradeRoute> Routes => _routes;

    public FactionEconomyService(DiplomacyService diplomacy)
    {
        _diplomacy = diplomacy;
    }

    public void Tick(float dt, List<string> events)
    {
        _tickTimer += dt;
        if (_tickTimer < 5f) return;
        _tickTimer = 0;

        // Evaluate trade routes: break routes with hostile factions.
        foreach (var route in _routes.Values.Where(r => r.Active).ToList())
        {
            float relation = _diplomacy.GetRelation(route.FromFaction, route.ToFaction);
            if (relation < -30f || _diplomacy.IsEmbargoed(route.FromFaction) || _diplomacy.IsEmbargoed(route.ToFaction))
            {
                route.Active = false;
                events.Add($"TradeRouteBroken:{route.Id}:{route.FromFaction}->{route.ToFaction}");
            }
            else
            {
                // Profitability based on relation.
                route.Profitability = 1f + relation / 100f;
                route.VolumePerMinute = MathF.Max(1f, 10f * route.Profitability);
            }
        }

        // Factions with good relations may establish new trade routes.
        foreach (var faction in _diplomacy.Factions.Values.Where(f => f.Id != "player_shared"))
        {
            foreach (var other in _diplomacy.Factions.Values)
            {
                if (other.Id == faction.Id) continue;
                float relation = _diplomacy.GetRelation(faction.Id, other.Id);
                if (relation > 40f && !_diplomacy.IsEmbargoed(faction.Id) && !_diplomacy.IsEmbargoed(other.Id) &&
                    !_routes.Values.Any(r => r.FromFaction == faction.Id && r.ToFaction == other.Id && r.Active))
                {
                    if (_random.NextDouble() < 0.15)
                    {
                        var route = new TradeRoute
                        {
                            FromFaction = faction.Id,
                            ToFaction = other.Id,
                            Resource = _random.Next(3) switch { 0 => "alloy", 1 => "crystal", _ => "fuel" },
                            VolumePerMinute = 10f,
                            Profitability = 1f + relation / 100f
                        };
                        _routes[route.Id] = route;
                        events.Add($"TradeRouteEstablished:{route.Id}:{faction.Id}->{other.Id}:{route.Resource}");
                    }
                }
            }
        }

        // Diplomatic decisions: hostile factions may declare embargo.
        foreach (var faction in _diplomacy.Factions.Values.Where(f => f.Id != "player_shared"))
        {
            float rel = _diplomacy.GetRelation(faction.Id, "player_shared");
            if (rel < -60f && _random.NextDouble() < 0.05)
            {
                events.Add($"Embargo:{faction.Id}:player_shared");
                // Break all trade routes with players.
                foreach (var route in _routes.Values.Where(r => r.Active && (r.FromFaction == faction.Id || r.ToFaction == faction.Id)))
                    route.Active = false;
            }
            else if (rel > 60f && _random.NextDouble() < 0.05)
            {
                events.Add($"AllianceProposal:{faction.Id}:player_shared");
            }
        }
    }

    public IEnumerable<TradeRoute> GetActiveRoutes(string factionId) =>
        _routes.Values.Where(r => r.Active && (r.FromFaction == factionId || r.ToFaction == factionId));

    public float GetTradeIncome(string factionId)
    {
        return _routes.Values
            .Where(r => r.Active && (r.FromFaction == factionId || r.ToFaction == factionId))
            .Sum(r => r.VolumePerMinute * r.Profitability);
    }
}
