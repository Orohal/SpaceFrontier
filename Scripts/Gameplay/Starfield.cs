using Godot;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// Deep-space environment: purple/blue nebula sky, dense starfield and a large
/// cratered planet, matching the HQ reference atmosphere.
/// </summary>
public partial class Starfield : Node3D
{
    public override void _Ready()
    {
        var rng = new Random(20261227);

        // Nebula sky dome (unshaded, viewed from inside).
        var skyTex = LoadTex("res://Assets/Textures/Environment/nebula_sky.png");
        if (skyTex != null)
        {
            var sky = new MeshInstance3D
            {
                Name = "NebulaSky",
                Mesh = new SphereMesh { Radius = 26000f, Height = 52000f, RadialSegments = 32, Rings = 16 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = skyTex,
                    EmissionEnabled = true,
                    Emission = Colors.White,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode = BaseMaterial3D.CullModeEnum.Front
                }
            };
            AddChild(sky);
        }

        // Star points on a large shell around the play area.
        var vertices = new Godot.Vector3[3200];
        var colors = new Color[3200];
        for (int i = 0; i < vertices.Length; i++)
        {
            float u = (float)rng.NextDouble() * 2f - 1f;
            float theta = (float)rng.NextDouble() * Mathf.Tau;
            float r = 18000f + (float)rng.NextDouble() * 5000f;
            float s = Mathf.Sqrt(1f - u * u);
            vertices[i] = new Godot.Vector3(r * s * Mathf.Cos(theta), r * u, r * s * Mathf.Sin(theta));
            float tint = 0.7f + (float)rng.NextDouble() * 0.3f;
            colors[i] = i % 13 == 0 ? new Color(tint * 0.85f, tint * 0.7f, 1f)
                      : i % 7 == 0 ? new Color(1f, tint * 0.85f, tint * 0.7f)
                      : new Color(tint, tint, tint);
        }

        var arrays = new Godot.Collections.Array();
        for (int i = 0; i < (int)Mesh.ArrayType.Max; i++) arrays.Add(new Godot.Variant());
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Points, arrays);
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            PointSize = 2.0f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled
        };
        mesh.SurfaceSetMaterial(0, mat);
        AddChild(new MeshInstance3D { Mesh = mesh });

        // Large cratered rocky planet in the background (upper right from approach).
        var planetTex = LoadTex("res://Assets/Textures/Environment/planet_rock.png");
        var planet = new MeshInstance3D
        {
            Name = "BackgroundPlanet",
            Mesh = new SphereMesh { Radius = 9500f, Height = 19000f, RadialSegments = 48, Rings = 24 },
            Position = new Vector3(17000f, 11000f, -4000f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.85f, 0.75f, 0.65f),
                AlbedoTexture = planetTex,
                Roughness = 0.9f,
                Metallic = 0.05f
            }
        };
        AddChild(planet);

        var sun = new DirectionalLight3D { LightColor = new Color(0.9f, 0.88f, 1f), LightEnergy = 1.6f };
        sun.RotationDegrees = new Godot.Vector3(-35f, 40f, 0f);
        AddChild(sun);
        AddChild(new OmniLight3D
        {
            LightColor = new Color(0.35f, 0.7f, 1f),
            LightEnergy = 3f,
            OmniRange = 220f,
            Position = new Godot.Vector3(0f, 18f, 0f)
        });
    }

    private static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
}
