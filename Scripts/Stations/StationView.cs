using Godot;

namespace SpaceFrontier.Stations;

/// <summary>
/// 3D visualization of the shared HQ station and player-built modules.
/// Built modules are mounted inside RotatingMainCylinder so they rotate about the
/// station's Z axis and generate artificial gravity (centrifuge), while the
/// docking sphere and rear reactor truss stay stationary.
/// </summary>
public partial class StationView : Node3D
{
    private readonly Dictionary<Guid, Node3D> _moduleNodes = [];
    private StationHeadquarters? _hq;
    private Node3D? _modulesContainer;

    public StationHeadquarters? Headquarters => _hq;

    public bool ShowReferencePlanes
    {
        get => _hq?.ShowReferencePlanes ?? false;
        set { if (_hq != null) _hq.ShowReferencePlanes = value; }
    }

    public override void _Ready() => EnsureBuilt();

    private void EnsureBuilt()
    {
        if (_hq != null) return;
        _hq = new StationHeadquarters { Name = "StationHQ" };
        AddChild(_hq);

        // Modules are children of the rotating cylinder -> they turn around Z (gravity).
        _modulesContainer = _hq.GravityModuleMount ?? new Node3D { Name = "StationModules" };
        if (_modulesContainer.GetParent() == null) AddChild(_modulesContainer);

        // Illumination near the docking approach for ships arriving at the front bay.
        AddChild(new OmniLight3D
        {
            Name = "DockingBeacon",
            LightColor = new Color(0.35f, 0.8f, 1f),
            LightEnergy = 8f,
            OmniRange = 900f,
            Position = new Vector3(0f, 0f, 80f)
        });

        // Walkable HQ interior: Landebucht, Markt/Atrium, Kontrollzentrum + teleporter pads.
        AddChild(StationInterior.Build());
    }

    public void Sync(StationState station, double delta)
    {
        EnsureBuilt();
        Position = new Godot.Vector3(station.Position.X, station.Position.Y, station.Position.Z);

        var valid = new HashSet<Guid>();
        int slot = 0;
        foreach (var module in station.Modules)
        {
            valid.Add(module.Id);
            if (!_moduleNodes.TryGetValue(module.Id, out var node))
            {
                node = CreateModuleNode(module.Type);
                _moduleNodes[module.Id] = node;
                _modulesContainer!.AddChild(node);
            }
            // Distribute modules around the centrifuge drum along the Z axis.
            // Module local +Y points radially outward (floor on outer hull -> gravity inward).
            int perRing = 6;
            float angle = (slot % perRing) * Mathf.Tau / perRing + Mathf.Pi / 6f;
            int ring = slot / perRing;
            float z = -StationHeadquarters.RotatingLength * 0.42f +
                      (ring % 8) * (StationHeadquarters.RotatingLength * 0.11f);
            float radius = StationHeadquarters.GravityModuleRingRadius;
            node.Position = new Godot.Vector3(
                Mathf.Cos(angle) * radius,
                Mathf.Sin(angle) * radius,
                z);
            node.RotationDegrees = new Godot.Vector3(0f, 0f, Mathf.RadToDeg(angle) - 90f);
            node.Scale = Godot.Vector3.One * (0.9f + module.Level * 0.15f);
            slot++;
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
            Mesh = new BoxMesh { Size = new Godot.Vector3(24f, 16f, 26f) }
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
