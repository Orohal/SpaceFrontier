namespace SpaceFrontier.Core;

/// <summary>Stable, transport-independent identifiers. Never use Godot peer IDs for persistence.</summary>
public readonly record struct EntityId(Guid Value)
{
    public static EntityId New() => new(Guid.NewGuid());
    public static EntityId Parse(string text) => new(Guid.Parse(text));
    public override string ToString() => Value.ToString("N");
}
