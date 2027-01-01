using Godot;

namespace SpaceFrontier.Stations;

/// <summary>
/// Three walkable HQ interior zones inside the non-rotating forward section:
/// Landebucht, Markt/Atrium, Kontrollzentrum. Each has a glowing teleporter pad
/// used with the HQ zone menu (T) to switch zones.
/// </summary>
public static class StationInterior
{
    private const string HullTex = "res://Assets/Textures/Station/CC0/hull_basecolor.png";
    private const string RibTex = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string DeckTex = "res://Assets/Textures/Station/CC0/hull_roughness.png";

    public static Node3D Build()
    {
        var root = new Node3D { Name = "StationInterior" };
        root.AddChild(BuildLandingBay());
        root.AddChild(BuildMarketAtrium());
        root.AddChild(BuildControlCenter());
        foreach (var zone in HqZones.All)
            root.AddChild(BuildTeleporter(zone));
        return root;
    }

    private const string KenneyKit = "res://Assets/Models/Kenney/StationKit/";

    /// <summary>Instantiates a CC0 Kenney Space Station Kit GLB prop (1 m scale).</summary>
    private static void AddProp(Node3D parent, string model, Vector3 pos, float rotY = 0f, float scale = 1f)
    {
        string path = KenneyKit + model + ".glb";
        if (!ResourceLoader.Exists(path)) return;
        var packed = ResourceLoader.Load<PackedScene>(path);
        var inst = packed?.Instantiate<Node3D>();
        if (inst is null) return;
        inst.Position = pos;
        inst.RotationDegrees = new Vector3(0f, rotY, 0f);
        inst.Scale = Vector3.One * scale;
        parent.AddChild(inst);
        inst.Name = "Kenney_" + model;
    }

    private static Node3D BuildLandingBay()
    {
        var bay = new Node3D { Name = "Landebucht" };
        // Open front hangar: floor Y=0, ceiling Y=30, Z from +20 to -70, X +/-80.
        bay.AddChild(Box(new Vector3(160, 2, 90), new Vector3(0, -1, -25), Mat(new Color(0.35f, 0.4f, 0.5f), 0.4f, 0.6f, 0f, HullTex, 6, 4)));
        bay.AddChild(Box(new Vector3(160, 2, 90), new Vector3(0, 30, -25), Mat(new Color(0.25f, 0.3f, 0.4f), 0.5f, 0.5f, 0f, RibTex, 6, 4)));
        bay.AddChild(Box(new Vector3(2, 30, 90), new Vector3(-80, 15, -25), Mat(new Color(0.3f, 0.36f, 0.46f), 0.5f, 0.5f, 0f, RibTex, 4, 2)));
        bay.AddChild(Box(new Vector3(2, 30, 90), new Vector3(80, 15, -25), Mat(new Color(0.3f, 0.36f, 0.46f), 0.5f, 0.5f, 0f, RibTex, 4, 2)));
        // Docking gantry around the parked fighter (Z=-35).
        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? -14f : 14f;
            float z = i % 2 == 0 ? -48f : -22f;
            bay.AddChild(Box(new Vector3(2, 24, 2), new Vector3(x, 12, z), Mat(new Color(0.75f, 0.8f, 0.88f), 0.7f, 0.3f, 0f, HullTex, 1, 3)));
        }
        bay.AddChild(Box(new Vector3(32, 2, 30), new Vector3(0, 24, -35), Mat(new Color(0.75f, 0.8f, 0.88f), 0.7f, 0.3f, 0f)));
        // Illuminated landing circle on the deck.
        bay.AddChild(Torus(9f, 10f, new Vector3(0, 0.08f, -35f), new Vector3(90f, 0f, 0f),
            Mat(new Color(0.25f, 0.9f, 1f), 0.2f, 0.1f, 2f)));
        bay.AddChild(new OmniLight3D { LightColor = new Color(0.55f, 0.8f, 1f), LightEnergy = 6f, OmniRange = 90f, Position = new Vector3(0, 22, -25) });
        bay.AddChild(Label("LANDEBUCHT", new Vector3(0, 18, 18)));
        // CC0 Kenney props: cargo containers, barriers, pipes along the hangar deck.
        for (int i = 0; i < 4; i++)
        {
            float z = -64f + i * 24f;
            AddProp(bay, i % 2 == 0 ? "container" : "container-tall", new Vector3(-70f, 0f, z), 90f);
            AddProp(bay, i % 2 == 0 ? "structure-barrier" : "skip", new Vector3(70f, 0f, z), -90f);
            AddProp(bay, "pipe-ring", new Vector3(-76f, 3f, z));
        }
        AddProp(bay, "pipe-bend", new Vector3(76f, 3f, -35f), 180f);
        return bay;
    }

    private static Node3D BuildMarketAtrium()
    {
        var hall = new Node3D { Name = "MarktAtrium" };
        const float zc = -635f;
        hall.AddChild(Cyl(95f, 95f, 2f, new Vector3(0, -1, zc),
            Mat(new Color(0.4f, 0.42f, 0.48f), 0.4f, 0.6f, 0f, HullTex, 8, 8)));
        hall.AddChild(Cyl(95f, 95f, 2f, new Vector3(0, 40, zc),
            Mat(new Color(0.25f, 0.3f, 0.4f), 0.5f, 0.5f, 0f, RibTex, 8, 8)));
        // Pillars + neon rings around the atrium.
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8f;
            hall.AddChild(Cyl(3f, 3f, 40f, new Vector3(Mathf.Cos(a) * 90f, 20, zc + Mathf.Sin(a) * 90f),
                Mat(new Color(0.3f, 0.36f, 0.46f), 0.6f, 0.4f, 0f, RibTex, 2, 4)));
            var stallColor = new Color(0.25f + (i % 3) * 0.2f, 0.55f, 0.75f);
            var stallPos = new Vector3(Mathf.Cos(a) * 55f, 2, zc + Mathf.Sin(a) * 55f);
            hall.AddChild(Box(new Vector3(12, 4, 8), stallPos,
                Mat(stallColor, 0.3f, 0.5f, 0.08f)));
            StationDetail.AddPanelTrim(hall, $"StallTrim{i + 1}", new Vector3(12, 4, 8), stallPos,
                new Color(0.75f, 0.82f, 0.9f));
        }
        hall.AddChild(Torus(93f, 95f, new Vector3(0, 20, zc), new Vector3(90f, 0f, 0f),
            Mat(new Color(0.3f, 0.85f, 1f), 0.2f, 0.1f, 1.6f)));
        // Central holographic column.
        hall.AddChild(Cyl(4f, 4f, 22f, new Vector3(0, 11, zc),
            Mat(new Color(0.2f, 0.85f, 1f), 0.1f, 0.1f, 2f)));
        hall.AddChild(new OmniLight3D { LightColor = new Color(0.5f, 0.85f, 1f), LightEnergy = 10f, OmniRange = 140f, Position = new Vector3(0, 25, zc) });
        hall.AddChild(Label("MARKT / ATRIUM", new Vector3(0, 16, zc + 95)));
        // CC0 Kenney market props around the central holo column.
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8f;
            var pos = new Vector3(Mathf.Cos(a) * 30f, 0f, zc + Mathf.Sin(a) * 30f);
            AddProp(hall, i % 2 == 0 ? "table-display" : "table-display-planet", pos, Mathf.RadToDeg(-a) + 90f);
            AddProp(hall, "chair", pos + new Vector3(Mathf.Cos(a) * 2.2f, 0f, Mathf.Sin(a) * 2.2f), Mathf.RadToDeg(-a));
            AddProp(hall, "container", pos + new Vector3(0f, 0f, Mathf.Sin(a) * 4f), Mathf.RadToDeg(a));
        }
        return hall;
    }

    private static Node3D BuildControlCenter()
    {
        var bridge = new Node3D { Name = "Kontrollzentrum" };
        const float zc = -1145f;
        bridge.AddChild(Cyl(85f, 85f, 2f, new Vector3(0, -1, zc),
            Mat(new Color(0.32f, 0.38f, 0.48f), 0.5f, 0.45f, 0f, HullTex, 6, 6)));
        bridge.AddChild(Cyl(85f, 85f, 2f, new Vector3(0, 28, zc),
            Mat(new Color(0.22f, 0.28f, 0.38f), 0.5f, 0.5f, 0f, RibTex, 6, 6)));
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12f;
            var conPos = new Vector3(Mathf.Cos(a) * 40f, 0.7f, zc + Mathf.Sin(a) * 40f);
            var console = Box(new Vector3(6, 1.4f, 2.5f), conPos,
                Mat(new Color(0.2f, 0.55f, 0.8f), 0.5f, 0.3f, 0.12f));
            console.RotationDegrees = new Vector3(0f, Mathf.RadToDeg(a) + 90f, 0f);
            bridge.AddChild(console);
            StationDetail.AddPanelTrim(bridge, $"ConsoleTrim{i + 1}", new Vector3(6, 1.4f, 2.5f), conPos,
                new Color(0.7f, 0.76f, 0.88f));
        }
        // Holo tactical table.
        bridge.AddChild(Cyl(8f, 8f, 1.4f, new Vector3(0, 0.7f, zc),
            Mat(new Color(0.15f, 0.45f, 0.75f), 0.3f, 0.2f, 0.8f)));
        bridge.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 3.5f, Height = 7f },
            MaterialOverride = Mat(new Color(0.25f, 0.9f, 1f), 0.1f, 0.1f, 2f),
            Position = new Vector3(0, 4f, zc)
        });
        // Forward viewport frame.
        bridge.AddChild(Box(new Vector3(80, 1.5f, 1.5f), new Vector3(0, 24, zc + 84), Mat(new Color(0.65f, 0.75f, 0.85f), 0.7f, 0.3f, 0f)));
        bridge.AddChild(Box(new Vector3(80, 1.5f, 1.5f), new Vector3(0, 3, zc + 84), Mat(new Color(0.65f, 0.75f, 0.85f), 0.7f, 0.3f, 0f)));
        bridge.AddChild(new OmniLight3D { LightColor = new Color(0.45f, 0.8f, 1f), LightEnergy = 8f, OmniRange = 120f, Position = new Vector3(0, 20, zc) });
        bridge.AddChild(Label("KONTROLLZENTRUM", new Vector3(0, 15, zc + 82)));
        // CC0 Kenney control-room consoles, displays and seats.
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12f;
            var pos = new Vector3(Mathf.Cos(a) * 37f, 0f, zc + Mathf.Sin(a) * 37f);
            float rot = Mathf.RadToDeg(-a) + 90f;
            AddProp(bridge, i % 3 == 0 ? "computer-system" : "computer-screen", pos, rot);
            AddProp(bridge, "chair", pos + new Vector3(Mathf.Cos(a) * 2.4f, 0f, Mathf.Sin(a) * 2.4f), rot + 180f);
        }
        AddProp(bridge, "display-wall", new Vector3(0f, 1f, zc - 60f), 0f, 2.5f);
        AddProp(bridge, "computer-wide", new Vector3(0f, 0f, zc - 12f), 0f, 1.4f);
        return bridge;
    }

    private static Node3D BuildTeleporter(HqZone zone)
    {
        var pad = new Node3D { Name = $"Teleporter_{zone}" };
        var sysPos = HqZones.Teleporter(zone);
        var p = new Vector3(sysPos.X, sysPos.Y, sysPos.Z);
        pad.AddChild(Cyl(3.2f, 3.2f, 0.16f, p + new Vector3(0, 0.08f, 0),
            Mat(new Color(0.15f, 0.5f, 0.75f), 0.4f, 0.3f, 0.6f)));
        pad.AddChild(Torus(2.8f, 3.3f, p + new Vector3(0, 0.2f, 0), new Vector3(90f, 0f, 0f),
            Mat(new Color(0.25f, 0.95f, 1f), 0.1f, 0.1f, 2.4f)));
        pad.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.25f, 0.9f, 1f), LightEnergy = 3f, OmniRange = 18f,
            Position = p + new Vector3(0, 2.5f, 0)
        });
        return pad;
    }

    private static MeshInstance3D Box(Vector3 size, Vector3 pos, StandardMaterial3D mat) =>
        new() { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = mat };

    private static MeshInstance3D Cyl(float top, float bottom, float height, Vector3 pos, StandardMaterial3D mat) =>
        new() { Mesh = new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = 32 }, Position = pos, MaterialOverride = mat };

    private static MeshInstance3D Torus(float inner, float outer, Vector3 pos, Vector3 rot, StandardMaterial3D mat) =>
        new() { Mesh = new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = 32, RingSegments = 6 }, Position = pos, RotationDegrees = rot, MaterialOverride = mat };

    private static Label3D Label(string text, Vector3 pos) => new()
    {
        Text = text,
        Position = pos,
        FontSize = 48,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        Modulate = new Color(0.5f, 0.9f, 1f)
    };

    private static StandardMaterial3D Mat(Color color, float metallic, float roughness, float emission,
        string? texture = null, float uvX = 1f, float uvY = 1f)
    {
        // Default structural surfaces to CC0 hull PBR so no interior surface is untextured.
        string? albedo = string.IsNullOrEmpty(texture) ? (emission <= 0f ? HullTex : null) : texture;
        string? normal = albedo == HullTex ? "res://Assets/Textures/Station/CC0/hull_normal.png" : null;
        string? ao = albedo == HullTex ? "res://Assets/Textures/Station/CC0/hull_ao.png" : null;
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness,
            EmissionEnabled = emission > 0f,
            Emission = color * emission * 0.45f,
            Uv1Scale = new Vector3(uvX, uvY, 1f),
            AlbedoTexture = LoadTex(albedo),
            NormalTexture = LoadTex(normal),
            AOTexture = LoadTex(ao),
            AOLightAffect = ao is null ? 0f : 0.7f
        };
    }

    private static Texture2D? LoadTex(string? path) =>
        string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)
            ? null : ResourceLoader.Load<Texture2D>(path);
}
