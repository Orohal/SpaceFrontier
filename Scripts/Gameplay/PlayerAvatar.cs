using Godot;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// 1.80 m crew avatar (spacesuit) with idle and walk animation.
/// Root origin = feet (y = 0), top of helmet = y = 1.80 m.
/// </summary>
public partial class PlayerAvatar : Node3D
{
    /// <summary>Fixed world calibration size in meters. NEVER scale the avatar; scale the environment instead.</summary>
    public const float HeightMeters = 1.80f;

    private Node3D? _leftArm;
    private Node3D? _rightArm;
    private Node3D? _leftLeg;
    private Node3D? _rightLeg;
    private Node3D? _head;
    private float _time;

    public float WalkSpeed { get; set; } = 1f;

    private static Texture2D? LoadTex(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    public override void _Ready()
    {
        // Calibration invariant: avatar must always remain unscaled at exactly 1.80 m.
        Scale = Vector3.One;
        // CC0 1.0 matte twill carbon composite suit texture (3d.freegameui.net).
        var suitTex = LoadTex("res://Assets/Textures/Avatar/suit_basecolor.png");
        var suitNormal = LoadTex("res://Assets/Textures/Avatar/suit_normal.png");
        var suitRough = LoadTex("res://Assets/Textures/Avatar/suit_roughness.png");
        foreach (var node in FindChildren("", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mi || mi.MaterialOverride is not StandardMaterial3D mat) continue;
            mat.AlbedoColor = new Color(
                Mathf.Clamp(mat.AlbedoColor.R * 2.4f, 0.55f, 0.95f),
                Mathf.Clamp(mat.AlbedoColor.G * 2.4f, 0.55f, 0.95f),
                Mathf.Clamp(mat.AlbedoColor.B * 2.4f, 0.55f, 0.95f));
            mat.EmissionEnabled = true;
            mat.Emission = mat.AlbedoColor * 0.45f;
            if (mi.Name != "Visor")
            {
                mat.AlbedoTexture = suitTex;
                mat.NormalTexture = suitNormal;
                mat.RoughnessTexture = suitRough;
                mat.Uv1Scale = new Vector3(3f, 3f, 1f);
            }
        }
        _leftArm = GetNodeOrNull<Node3D>("LeftArm");
        _rightArm = GetNodeOrNull<Node3D>("RightArm");
        _leftLeg = GetNodeOrNull<Node3D>("LeftLeg");
        _rightLeg = GetNodeOrNull<Node3D>("RightLeg");
        _head = GetNodeOrNull<Node3D>("Head");
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        float swing = Mathf.Sin(_time * 6f * WalkSpeed) * Mathf.Clamp(WalkSpeed, 0f, 1.5f) * 12f;
        float idle = Mathf.Sin(_time * 1.6f) * 1.2f;

        if (_leftArm != null) _leftArm.RotationDegrees = new Vector3(swing, 0f, 0f);
        if (_rightArm != null) _rightArm.RotationDegrees = new Vector3(-swing, 0f, 0f);
        if (_leftLeg != null) _leftLeg.RotationDegrees = new Vector3(swing * 0.6f, 0f, 0f);
        if (_rightLeg != null) _rightLeg.RotationDegrees = new Vector3(-swing * 0.6f, 0f, 0f);
        if (_head != null) _head.RotationDegrees = new Vector3(0f, Mathf.Sin(_time * 0.7f) * 4f, 0f);
    }
}
