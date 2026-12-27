using System.Numerics;
using SpaceFrontier.Core;

namespace SpaceFrontier.Ships;

/// <summary>Authoritative runtime state of a ship (replicated snapshot uses a copy of these fields).</summary>
public sealed class ShipState
{
    public EntityId Id { get; init; } = EntityId.New();
    public EntityId OwnerId { get; set; }
    public string DefinitionId { get; set; } = ShipDefinition.Fighter.Id;
    public string Name { get; set; } = "Ship";
    public string FactionId { get; set; } = "player_shared";
    public bool IsPlayerControlled { get; set; }
    public bool IsNpc { get; set; }

    public Vector3 Position { get; set; }
    public Quaternion Orientation { get; set; } = Quaternion.Identity;
    public Vector3 Velocity { get; set; }
    public Vector3 AngularVelocity { get; set; }

    public float Hull { get; set; } = 90f;
    public float Shield { get; set; } = 55f;
    public float Energy { get; set; } = 100f;
    public float WeaponCooldown { get; set; }
    public int Version { get; set; }

    /// <summary>Damaged subsystems reduce effectiveness; 0 = intact, 1 = destroyed.</summary>
    public Dictionary<string, float> Subsystems { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["engines"] = 0f,
        ["weapons"] = 0f,
        ["shields"] = 0f,
        ["sensors"] = 0f
    };

    public EntityId? TargetId { get; set; }
    public bool WantsFire { get; set; }
    public bool Alive => Hull > 0f;

    public ShipDefinition GetDefinition() =>
        ShipDefinition.Catalog.TryGetValue(DefinitionId, out var def) ? def : ShipDefinition.Fighter;
}
