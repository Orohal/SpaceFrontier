using Godot;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;
using SpaceFrontier.Core;

namespace SpaceFrontier.Networking;

/// <summary>Maps network entity IDs to Godot Node3D visuals and applies interpolated transforms.</summary>
public partial class NetworkObjectRegistry : Node
{
    private readonly Dictionary<EntityId, Node3D> _nodes = [];
    private Node3D? _shipContainer;
    private Node3D? _projectileContainer;

    public void BindContainers(Node3D shipContainer, Node3D projectileContainer)
    {
        _shipContainer = shipContainer;
        _projectileContainer = projectileContainer;
    }

    public Node3D? Get(EntityId id) => _nodes.GetValueOrDefault(id);

    public void Register(EntityId id, Node3D node)
    {
        if (_nodes.TryGetValue(id, out var existing) && IsInstanceValid(existing))
            existing.QueueFree();
        _nodes[id] = node;
    }

    public void Remove(EntityId id)
    {
        if (_nodes.Remove(id, out var node) && IsInstanceValid(node)) node.QueueFree();
    }

    public void ApplyTransform(EntityId id, Vec3 position, Quat orientation)
    {
        if (!_nodes.TryGetValue(id, out var node) || !IsInstanceValid(node)) return;
        node.Position = new Godot.Vector3(position.X, position.Y, position.Z);
        node.Quaternion = new Godot.Quaternion(orientation.X, orientation.Y, orientation.Z, orientation.W);
    }

    public void ClearAll()
    {
        foreach (var node in _nodes.Values)
            if (IsInstanceValid(node)) node.QueueFree();
        _nodes.Clear();
        _shipContainer = null;
        _projectileContainer = null;
    }
}
