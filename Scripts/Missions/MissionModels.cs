using SpaceFrontier.Core;
using SpaceFrontier.Economy;

namespace SpaceFrontier.Missions;

public enum MissionObjectiveType
{
    Patrol,
    Eliminate,
    Escort,
    Defend,
    Explore,
    Rescue,
    Transport,
    Bounty,
    Sabotage,
    Diplomacy,
    ResourceCollection
}

public sealed record MissionObjective(
    string Id,
    MissionObjectiveType Type,
    string Description,
    int RequiredCount,
    bool Optional,
    string? TargetFactionId = null);

public sealed record MissionDefinition(
    string Id,
    string Title,
    string FactionId,
    bool Coop,
    int Difficulty,
    float TimeLimitSeconds,
    IReadOnlyList<MissionObjective> Objectives,
    ResourceSet Reward,
    string? NextMissionId)
{
    public static MissionDefinition FirstContact { get; } = new(
        "first_contact", "Erste Patrouille", "player_shared", true, 1, 0f,
        [new("patrol", MissionObjectiveType.Patrol, "Erkunde den Sektor um Station Meridian", 1, false)],
        new ResourceSet { Alloy = 150, Crystal = 30, ResearchData = 25 },
        "meridian_skirmish");

    public static MissionDefinition MeridianSkirmish { get; } = new(
        "meridian_skirmish", "Meridian-Gefecht", "player_shared", true, 2, 300f,
        [new("eliminate", MissionObjectiveType.Eliminate, "Zerstöre angreifende Raubritter", 2, false),
         new("survive_station", MissionObjectiveType.Defend, "Halte Station Meridian", 1, true)],
        new ResourceSet { Alloy = 400, Crystal = 90, Fuel = 150 },
        null);

    public static MissionDefinition EscortConvoy { get; } = new(
        "escort_convoy", "Konvoi-Eskorte", "velari_concord", true, 2, 240f,
        [new("escort", MissionObjectiveType.Escort, "Eskortiere den Handelskonvoi sicher", 1, false),
         new("eliminate_threats", MissionObjectiveType.Eliminate, "Zerstoere Angreifer", 3, true)],
        new ResourceSet { Crystal = 120, Fuel = 80, ResearchData = 40 },
        "deep_space_survey");

    public static MissionDefinition DeepSpaceSurvey { get; } = new(
        "deep_space_survey", "Tiefraum-Erkundung", "solari_order", true, 3, 600f,
        [new("explore", MissionObjectiveType.Explore, "Erkunde 3 unbekannte Sektoren", 3, false),
         new("discover", MissionObjectiveType.ResourceCollection, "Sammle Proben", 5, true)],
        new ResourceSet { ResearchData = 200, Crystal = 60 },
        "bounty_hunt");

    public static MissionDefinition BountyHunt { get; } = new(
        "bounty_hunt", "Kopfgeldjagd", "player_shared", false, 3, 300f,
        [new("bounty", MissionObjectiveType.Bounty, "Eliminiere das Kopfgeldziel", 1, false)],
        new ResourceSet { Alloy = 600, Crystal = 150, Fuel = 200 },
        null);

    public static MissionDefinition ResourceRun { get; } = new(
        "resource_run", "Ressourcentransport", "player_shared", true, 1, 180f,
        [new("transport", MissionObjectiveType.Transport, "Transportiere 500 Legierung zur Station", 1, false)],
        new ResourceSet { Alloy = 200, Fuel = 100 },
        "first_contact");

    public static IReadOnlyDictionary<string, MissionDefinition> Catalog { get; } =
        new Dictionary<string, MissionDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [FirstContact.Id] = FirstContact,
            [MeridianSkirmish.Id] = MeridianSkirmish,
            [EscortConvoy.Id] = EscortConvoy,
            [DeepSpaceSurvey.Id] = DeepSpaceSurvey,
            [BountyHunt.Id] = BountyHunt,
            [ResourceRun.Id] = ResourceRun
        };
}

public sealed class MissionProgress
{
    public string MissionId { get; init; } = "";
    public Dictionary<string, int> Counts { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public float Elapsed { get; set; }
    public bool Completed { get; set; }
    public bool Failed { get; set; }
    public HashSet<EntityId> Participants { get; init; } = [];
}
