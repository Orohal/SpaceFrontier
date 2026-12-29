using Godot;

namespace SpaceFrontier.Gameplay;

/// <summary>Procedural deep-space starfield, nebula haze and lighting without external assets.</summary>
public partial class Starfield : Node3D
{
    public override void _Ready()
    {
        var rng = new Random(20261227);
        var vertices = new Godot.Vector3[2600];
        var colors = new Color[2600];
        for (int i = 0; i < vertices.Length; i++)
        {
            // Uniform distribution on a sphere shell around the play area.
            float u = (float)rng.NextDouble() * 2f - 1f;
            float theta = (float)rng.NextDouble() * Mathf.Tau;
            // Shell far outside the 8,064.5 m headquarters station.
            float r = 18000f + (float)rng.NextDouble() * 6000f;
            float s = Mathf.Sqrt(1f - u * u);
            vertices[i] = new Godot.Vector3(r * s * Mathf.Cos(theta), r * u, r * s * Mathf.Sin(theta));
            float tint = 0.65f + (float)rng.NextDouble() * 0.35f;
            colors[i] = i % 17 == 0 ? new Color(tint, tint * 0.85f, 1f) : new Color(tint, tint, tint);
        }

        // Godot 4 expects Mesh.ARRAY_MAX slots (vertices at index 0, colors at index 3).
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
            PointSize = 2.2f,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled
        };
        mesh.SurfaceSetMaterial(0, mat);
        AddChild(new MeshInstance3D { Mesh = mesh });

        var sun = new DirectionalLight3D { LightColor = new Color(0.85f, 0.92f, 1f), LightEnergy = 1.4f };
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
}
