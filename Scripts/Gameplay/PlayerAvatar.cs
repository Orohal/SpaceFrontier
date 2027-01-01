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
        // Avatar textures derived from the 4 reference sheets in Assets/Textures/Avatar/Refs/.
        var suitTex = LoadTex("res://Assets/Textures/Avatar/suit_basecolor.png");
        var suitNormal = LoadTex("res://Assets/Textures/Avatar/suit_normal.png");
        var suitRough = LoadTex("res://Assets/Textures/Avatar/suit_roughness.png");
        var faceTex = LoadTex("res://Assets/Textures/Avatar/face.png");
        var packTex = LoadTex("res://Assets/Textures/Avatar/backpack.png");

        foreach (var node in FindChildren("", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mi || mi.MaterialOverride is not StandardMaterial3D mat) continue;
            if (mi.Name == "Visor")
            {
                // Helmet visor shows the face from the reference front view.
                mat.AlbedoColor = new Color(0.95f, 0.98f, 1f);
                mat.AlbedoTexture = faceTex;
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.25f, 0.35f, 0.45f);
                continue;
            }
            if (mi.Name == "Pack")
            {
                mat.AlbedoColor = new Color(0.95f, 0.95f, 0.95f);
                mat.AlbedoTexture = packTex;
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.2f, 0.25f, 0.3f);
                continue;
            }
            // Gloves and boots stay dark charcoal; suit/helmet use ivory textured fabric.
            bool darkPart = mi.Name == "Hand" || mi.Name == "Boot";
            mat.AlbedoColor = darkPart
                ? new Color(0.28f, 0.3f, 0.34f)
                : new Color(0.95f, 0.94f, 0.9f);
            mat.EmissionEnabled = true;
            mat.Emission = mat.AlbedoColor * 0.32f;
            if (!darkPart)
            {
                mat.AlbedoTexture = suitTex;
                mat.NormalTexture = suitNormal;
                mat.RoughnessTexture = suitRough;
                mat.Uv1Scale = new Vector3(2f, 2f, 1f);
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
