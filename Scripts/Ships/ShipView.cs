using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Ships;

/// <summary>Procedural ship geometry scaled by class, with engine glow and shield bubble.</summary>
public partial class ShipView : Node3D
{
    public EntityId ShipId { get; set; }
    private MeshInstance3D? _shield;
    private Node3D? _modelNode;
    private Node3D? _cockpitNode;

    public static ShipView Create(ShipState ship)
    {
        var def = ship.GetDefinition();
        var view = new ShipView { ShipId = ship.Id, Name = $"Ship_{ship.Id}" };
        float scale = Mathf.Clamp(def.Radius / 2.4f, 0.85f, 7f);

        // Try to load actual 3D model from ModelPath.
        if (!string.IsNullOrEmpty(def.ModelPath) && ResourceLoader.Exists(def.ModelPath))
        {
            var packed = ResourceLoader.Load<PackedScene>(def.ModelPath);
            if (packed != null)
            {
                var model = packed.Instantiate<Node3D>();
                model.Scale = Godot.Vector3.One * scale;
                view.AddChild(model);
                // Exterior and cockpit live inside the instantiated scene (e.g. Fighter_02/Model).
                view._modelNode = model.FindChild("Model", true, false) as Node3D;
                view._cockpitNode = model.FindChild("Cockpit", true, false) as Node3D;
                // Add engine glow
                var engineGlow = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.3f, Height = 0.6f } };
                engineGlow.Position = new Godot.Vector3(0f, 0f, 2.3f * scale);
                engineGlow.Scale = Godot.Vector3.One * scale;
                engineGlow.MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.25f, 0.9f, 1f),
                    EmissionEnabled = true,
                    Emission = new Color(0.25f, 0.9f, 1f) * 2f,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                view.AddChild(engineGlow);
                return view;
            }
        }

        var hull = new MeshInstance3D { Mesh = new BoxMesh { Size = new Godot.Vector3(1.8f, 0.6f, 4.2f) } };
        hull.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = ship.FactionId == "player_shared" ? new Color(0.35f, 0.72f, 0.95f) : new Color(0.92f, 0.28f, 0.22f),
            Metallic = 0.65f, Roughness = 0.3f
        };
        hull.Scale = Godot.Vector3.One * scale;
        view.AddChild(hull);

        var wings = new MeshInstance3D { Mesh = new BoxMesh { Size = new Godot.Vector3(4.4f, 0.18f, 1.5f) } };
        wings.Position = new Godot.Vector3(0f, 0f, 0.6f);
        wings.MaterialOverride = hull.MaterialOverride;
        wings.Scale = Godot.Vector3.One * scale;
        view.AddChild(wings);

        var engine = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f } };
        engine.Position = new Godot.Vector3(0f, 0f, 2.3f * scale);
        engine.Scale = Godot.Vector3.One * scale;
        engine.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.9f, 1f),
            EmissionEnabled = true,
            Emission = new Color(0.25f, 0.9f, 1f) * 2f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        view.AddChild(engine);

        var shield = new MeshInstance3D { Mesh = new SphereMesh { Radius = def.Radius * 1.08f, Height = def.Radius * 2.16f } };
        shield.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.75f, 1f, 0.14f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        view.AddChild(shield);
        view._shield = shield;
        return view;
    }

    /// <summary>In cockpit view hide the exterior mesh so the pilot sees space through the frame.</summary>
    public void SetCockpitMode(bool cockpit)
    {
        if (_modelNode is not null) _modelNode.Visible = !cockpit;
        if (_cockpitNode is not null) _cockpitNode.Visible = cockpit;
    }

    public void UpdateVisual(ShipState ship)
    {
        var def = ship.GetDefinition();
        if (_shield is not null)
        {
            float ratio = def.ShieldMax > 0 ? ship.Shield / def.ShieldMax : 0f;
            _shield.Visible = ratio > 0.02f;
            _shield.Scale = Godot.Vector3.One * (0.98f + ratio * 0.04f);
        }
        Visible = ship.Alive;
    }
}
