using Godot;

namespace SpaceFrontier.Stations;

/// <summary>
/// Bevel/chamfer trim and surface greebling for HQ hulls and interior modules,
/// breaking up flat primitive silhouettes with layered detail.
/// </summary>
public static class StationDetail
{
    private const string RibTex = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string RibNormal = "res://Assets/Textures/Station/CC0/rib_normal.png";
    private const string RibAO = "res://Assets/Textures/Station/CC0/rib_ao.png";

    /// <summary>Narrow dark chamfer collars flanking a joint to soften hard 90° edges.</summary>
    public static void AddChamferJoint(Node3D parent, string name, float radius, float z)
    {
        foreach (float off in new[] { -6f, 6f })
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = $"{name}_Chamfer{(off < 0 ? "A" : "B")}",
                Mesh = new TorusMesh { InnerRadius = radius - 4f, OuterRadius = radius + 7f, Rings = 72, RingSegments = 8 },
                Position = new Vector3(0f, 0f, z + off),
                RotationDegrees = new Vector3(90f, 0f, 0f),
                MaterialOverride = Mat(new Color(0.24f, 0.27f, 0.33f), 0.75f, 0.35f)
            });
        }
    }

    /// <summary>Vents, conduits, sensor pods and antennae around a station hull section.</summary>
    public static void AddHullGreebles(Node3D parent, float radius, float halfLength, int count = 10)
    {
        var dark = Mat(new Color(0.22f, 0.25f, 0.31f), 0.65f, 0.4f);
        var metal = Mat(new Color(0.62f, 0.66f, 0.74f), 0.8f, 0.28f);
        var glow = Mat(new Color(0.3f, 0.85f, 1f), 0.2f, 0.1f, 1.4f);

        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.39996f; // golden angle distribution
            float z = -halfLength * 0.85f + (i + 0.5f) / count * halfLength * 1.7f;
            float cx = Mathf.Cos(angle) * (radius + 3f);
            float cy = Mathf.Sin(angle) * (radius + 3f);
            float deg = Mathf.RadToDeg(angle);

            // Vent / equipment pod
            var pod = new MeshInstance3D
            {
                Name = $"GreeblePod{i + 1}",
                Mesh = new BoxMesh { Size = new Vector3(6f, 14f, 34f) },
                Position = new Vector3(cx, cy, z),
                RotationDegrees = new Vector3(0f, 0f, deg - 90f),
                MaterialOverride = i % 3 == 0 ? metal : dark
            };
            parent.AddChild(pod);

            // Conduit pipe running along the hull
            parent.AddChild(new MeshInstance3D
            {
                Name = $"GreeblePipe{i + 1}",
                Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 120f, RadialSegments = 8 },
                Position = new Vector3(Mathf.Cos(angle + 0.12f) * (radius + 2f),
                                      Mathf.Sin(angle + 0.12f) * (radius + 2f), z),
                RotationDegrees = new Vector3(90f, 0f, 0f),
                MaterialOverride = metal
            });

            // Small beacon / sensor light
            if (i % 2 == 0)
                parent.AddChild(new MeshInstance3D
                {
                    Name = $"GreebleBeacon{i + 1}",
                    Mesh = new SphereMesh { Radius = 2.4f, Height = 4.8f },
                    Position = new Vector3(Mathf.Cos(angle) * (radius + 9f),
                                          Mathf.Sin(angle) * (radius + 9f), z + 18f),
                    MaterialOverride = glow
                });
        }
    }

    /// <summary>Beveled trim frame around an interior panel/console (4 chamfer strips).</summary>
    public static void AddPanelTrim(Node3D parent, string name, Vector3 size, Vector3 pos, Color color)
    {
        var trimMat = Mat(color, 0.7f, 0.3f);
        float w = size.X * 0.5f, h = size.Y * 0.5f;
        parent.AddChild(new MeshInstance3D
        {
            Name = name + "_TrimTop",
            Mesh = new BoxMesh { Size = new Vector3(size.X + 0.24f, 0.12f, size.Z + 0.24f) },
            Position = pos + new Vector3(0f, h, 0f),
            MaterialOverride = trimMat
        });
        parent.AddChild(new MeshInstance3D
        {
            Name = name + "_TrimBottom",
            Mesh = new BoxMesh { Size = new Vector3(size.X + 0.24f, 0.12f, size.Z + 0.24f) },
            Position = pos - new Vector3(0f, h, 0f),
            MaterialOverride = trimMat
        });
        foreach (float s in new[] { -1f, 1f })
            parent.AddChild(new MeshInstance3D
            {
                Name = name + (s < 0 ? "_TrimL" : "_TrimR"),
                Mesh = new BoxMesh { Size = new Vector3(0.12f, size.Y, size.Z + 0.24f) },
                Position = pos + new Vector3(s * w, 0f, 0f),
                MaterialOverride = trimMat
            });
    }

    /// <summary>Instantiates a CC0 Kenney Space Station Kit GLB prop at arbitrary scale.</summary>
    public static void AddKenneyProp(Node3D parent, string model, Vector3 pos, float rotY = 0f, float scale = 1f)
    {
        string path = "res://Assets/Models/Kenney/StationKit/" + model + ".glb";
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

    public static StandardMaterial3D Mat(Color color, float metallic, float roughness, float emission = 0f) => new()
    {
        AlbedoColor = color,
        Metallic = metallic,
        Roughness = roughness,
        EmissionEnabled = emission > 0f,
        Emission = color * emission,
        AlbedoTexture = Tex(RibTex),
        NormalTexture = Tex(RibNormal),
        AOTexture = Tex(RibAO),
        AOLightAffect = 0.7f,
        Uv1Scale = new Vector3(2f, 2f, 1f)
    };

    private static Texture2D? Tex(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
}
