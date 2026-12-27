using Godot;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Stations;

/// <summary>Procedural 3D visualization of the shared station and its modules.</summary>
public partial class StationView : Node3D
{
    private readonly Dictionary<Guid, Node3D> _moduleNodes = [];
    private float _spin;

    public override void _Ready()
    {
        var hub = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 6f, BottomRadius = 6f, Height = 14f, RadialSegments = 16 }
        };
        hub.MaterialOverride = HullMaterial(new Color(0.45f, 0.56f, 0.68f));
        AddChild(hub);

        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 17f, OuterRadius = 19.5f, Rings = 32, RingSegments = 8 }
        };
        ring.MaterialOverride = HullMaterial(new Color(0.28f, 0.62f, 0.82f), emission: 0.35f);
        AddChild(ring);

        var core = new MeshInstance3D { Mesh = new SphereMesh { Radius = 3.2f, Height = 6.4f } };
        core.MaterialOverride = HullMaterial(new Color(0.3f, 0.85f, 1f), emission: 1.2f);
        AddChild(core);

        var beacon = new OmniLight3D { LightColor = new Color(0.3f, 0.8f, 1f), LightEnergy = 6f, OmniRange = 120f };
        AddChild(beacon);
    }

    public void Sync(StationState station, double delta)
    {
        _spin += (float)delta * 0.06f;
        RotationDegrees = new Godot.Vector3(0f, Mathf.RadToDeg(_spin), 0f);
        var valid = new HashSet<Guid>();
        foreach (var module in station.Modules)
        {
            valid.Add(module.Id);
            if (!_moduleNodes.TryGetValue(module.Id, out var node))
            {
                node = CreateModuleNode(module.Type);
                _moduleNodes[module.Id] = node;
                AddChild(node);
            }
            node.Position = new Godot.Vector3(module.Position.X, module.Position.Y, module.Position.Z);
            node.Scale = Godot.Vector3.One * (0.9f + module.Level * 0.15f);
        }
        foreach (var (id, node) in _moduleNodes.ToArray())
            if (!valid.Contains(id)) { node.QueueFree(); _moduleNodes.Remove(id); }
    }

    private static Node3D CreateModuleNode(ModuleType type)
    {
        var root = new Node3D { Name = $"Module_{type}" };
        Color color = type switch
        {
            ModuleType.WeaponPlatform => new Color(0.95f, 0.35f, 0.25f),
            ModuleType.ShieldGenerator => new Color(0.4f, 0.9f, 1f),
            ModuleType.PowerPlant => new Color(1f, 0.8f, 0.3f),
            ModuleType.ResearchCenter => new Color(0.7f, 0.5f, 1f),
            ModuleType.Shipyard or ModuleType.Hangar => new Color(0.5f, 0.75f, 0.65f),
            _ => new Color(0.6f, 0.68f, 0.78f)
        };
        var mesh = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Godot.Vector3(5f, 3.2f, 5f) }
        };
        mesh.MaterialOverride = HullMaterial(color, emission: 0.4f);
        root.AddChild(mesh);
        return root;
    }

    private static StandardMaterial3D HullMaterial(Color color, float emission = 0f) => new()
    {
        AlbedoColor = color,
        Metallic = 0.55f,
        Roughness = 0.35f,
        EmissionEnabled = emission > 0f,
        Emission = color * emission
    };
}
