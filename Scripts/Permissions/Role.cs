namespace SpaceFrontier.Permissions;

public enum Role
{
    StationCommander = 1,
    DeputyCommander = 2,
    Engineer = 3,
    Pilot = 4,
    FleetCommander = 5,
    Trader = 6,
    Researcher = 7,
    CrewMember = 8
}

public enum Permission
{
    BuildModule,
    SpendResources,
    BuildShip,
    RepairShip,
    StartMission,
    ManageDefense,
    ManageRoles,
    Trade,
    Research,
    DepositResources
}

public sealed record AuditEntry(
    long Tick,
    DateTimeOffset Timestamp,
    string ActorId,
    string Action,
    string Target,
    bool Allowed,
    string Details);
