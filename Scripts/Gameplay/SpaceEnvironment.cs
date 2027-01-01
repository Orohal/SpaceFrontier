using Godot;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// Filmic space rendering: panorama nebula sky, ACES tonemapping, subtle glow,
/// SSAO and a reflection probe so metallic hulls reflect the nebula/planet.
/// </summary>
public partial class SpaceEnvironment : Node3D
{
    public override void _Ready()
    {
        var skyTex = ResourceLoader.Exists("res://Assets/Textures/Environment/nebula_sky.png")
            ? ResourceLoader.Load<Texture2D>("res://Assets/Textures/Environment/nebula_sky.png") : null;

        var sky = new Sky();
        if (skyTex != null)
            sky.SkyMaterial = new PanoramaSkyMaterial { Panorama = skyTex };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSkyContribution = 1f,
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            GlowEnabled = true,
            GlowIntensity = 0.45f,
            GlowBloom = 0.25f,
            GlowHdrThreshold = 0.95f,
            SsaoEnabled = true,
            SsaoRadius = 2.5f,
            SsaoIntensity = 1.2f
        };

        AddChild(new WorldEnvironment { Name = "WorldEnv", Environment = env });

        // Sky reflection probe for PBR metallic surfaces in the play area.
        var probe = new ReflectionProbe
        {
            Name = "SkyReflectionProbe",
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
            Size = new Vector3(6000f, 6000f, 12000f),
            Position = new Vector3(0f, 0f, -4000f),
            MaxDistance = 8000f,
            Intensity = 0.8f,
            Interior = false
        };
        AddChild(probe);
    }
}
