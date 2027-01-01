using Godot;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// 1.80 m crew avatar (spacesuit) with idle and walk animation.
/// Root origin = feet (y = 0), top of helmet = y = 1.80 m.
/// </summary>
[Tool]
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
    private Vector3 _lastPosition;
    private float _smoothedSpeed;
    private float _inputMove;

    /// <summary>Current normalized walk animation speed (0 = standing still).</summary>
    public float WalkSpeed { get; private set; }

    /// <summary>Feed normalized movement input each frame for responsive animation despite 20 Hz replication.</summary>
    public void SetMovement(float normalizedSpeed) => _inputMove = Mathf.Clamp(normalizedSpeed, 0f, 1.5f);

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
        var suitAo = LoadTex("res://Assets/Textures/Avatar/suit_ao.png");

        foreach (var node in FindChildren("", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D mi || mi.MaterialOverride is not StandardMaterial3D mat) continue;
            if (mi.Name == "Visor")
            {
                // Helmet visor shows the face from the reference front view.
                mat.AlbedoColor = new Color(0.95f, 0.98f, 1f);
                mat.AlbedoTexture = faceTex;
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.18f, 0.2f, 0.24f);
                continue;
            }
            if (mi.Name == "Pack")
            {
                mat.AlbedoColor = new Color(0.95f, 0.95f, 0.95f);
                mat.AlbedoTexture = packTex;
                mat.AOTexture = suitAo;
                mat.AOLightAffect = 0.6f;
                mat.EmissionEnabled = false;
                continue;
            }
            // Gloves and boots stay dark charcoal; suit/helmet use ivory textured fabric.
            bool darkPart = mi.Name == "Hand" || mi.Name == "Boot";
            mat.AlbedoColor = darkPart
                ? new Color(0.28f, 0.3f, 0.34f)
                : new Color(0.95f, 0.94f, 0.9f);
            mat.EmissionEnabled = false;
            if (!darkPart)
            {
                mat.AlbedoTexture = suitTex;
                mat.NormalTexture = suitNormal;
                mat.RoughnessTexture = suitRough;
                mat.AOTexture = suitAo;
                mat.AOLightAffect = 0.6f;
                mat.Uv1Scale = new Vector3(2f, 2f, 1f);
            }
        }

        AddSuitDetailing();
        _leftArm = GetNodeOrNull<Node3D>("LeftArm");
        _rightArm = GetNodeOrNull<Node3D>("RightArm");
        _leftLeg = GetNodeOrNull<Node3D>("LeftLeg");
        _rightLeg = GetNodeOrNull<Node3D>("RightLeg");
        _head = GetNodeOrNull<Node3D>("Head");
        _lastPosition = GlobalPosition;
    }

    /// <summary>Adds beveled trim and equipment detail to the procedural suit mesh.</summary>
    private void AddSuitDetailing()
    {
        var trim = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.32f, 0.34f, 0.38f), Metallic = 0.55f, Roughness = 0.4f
        };
        var ivory = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.86f, 0.84f, 0.78f), Metallic = 0.15f, Roughness = 0.65f,
            AlbedoTexture = LoadTex("res://Assets/Textures/Avatar/suit_basecolor.png"),
            AOTexture = LoadTex("res://Assets/Textures/Avatar/suit_ao.png"),
            AOLightAffect = 0.6f
        };
        var pad = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.16f, 0.18f, 0.21f), Metallic = 0.2f, Roughness = 0.7f
        };

        // Neck collar ring and utility belt (chamfered silhouette).
        AddChild(new MeshInstance3D
        {
            Name = "SuitCollar",
            Mesh = new TorusMesh { InnerRadius = 0.13f, OuterRadius = 0.17f, Rings = 24, RingSegments = 8 },
            Position = new Vector3(0f, 1.50f, 0f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            MaterialOverride = trim
        });
        AddChild(new MeshInstance3D
        {
            Name = "SuitBelt",
            Mesh = new TorusMesh { InnerRadius = 0.20f, OuterRadius = 0.235f, Rings = 32, RingSegments = 8 },
            Position = new Vector3(0f, 0.95f, 0f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            MaterialOverride = trim
        });
        // Helmet rim.
        AddChild(new MeshInstance3D
        {
            Name = "HelmetRim",
            Mesh = new TorusMesh { InnerRadius = 0.155f, OuterRadius = 0.18f, Rings = 28, RingSegments = 6 },
            Position = new Vector3(0f, 1.68f, -0.06f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            MaterialOverride = trim
        });
        // Shoulder pads and knee pads.
        foreach (float s in new[] { -1f, 1f })
        {
            AddChild(new MeshInstance3D
            {
                Name = s < 0 ? "ShoulderPadL" : "ShoulderPadR",
                Mesh = new SphereMesh { Radius = 0.115f, Height = 0.14f },
                Position = new Vector3(s * 0.28f, 1.42f, 0f),
                MaterialOverride = ivory
            });
            AddChild(new MeshInstance3D
            {
                Name = s < 0 ? "KneePadL" : "KneePadR",
                Mesh = new BoxMesh { Size = new Vector3(0.16f, 0.18f, 0.06f) },
                Position = new Vector3(s * 0.11f, 0.48f, -0.11f),
                MaterialOverride = pad
            });
            // Chest harness strap.
            AddChild(new MeshInstance3D
            {
                Name = s < 0 ? "HarnessL" : "HarnessR",
                Mesh = new BoxMesh { Size = new Vector3(0.045f, 0.42f, 0.03f) },
                Position = new Vector3(s * 0.11f, 1.25f, -0.20f),
                RotationDegrees = new Vector3(0f, 0f, s * 8f),
                MaterialOverride = trim
            });
        }
    }

    public override void _Process(double delta)
    {
        if (delta <= 0) return;
        float dt = (float)delta;
        // Derive actual movement from world position changes; no limb swing when stationary.
        float instantSpeed = GlobalPosition.DistanceTo(_lastPosition) / dt;
        _lastPosition = GlobalPosition;
        float target = MathF.Max(instantSpeed / 2.4f, _inputMove);
        _inputMove = 0f;
        float blend = Mathf.Clamp(dt * (target > _smoothedSpeed ? 14f : 6f), 0f, 1f);
        _smoothedSpeed += (target - _smoothedSpeed) * blend;
        if (_smoothedSpeed < 0.03f) _smoothedSpeed = 0f;
        WalkSpeed = _smoothedSpeed;

        float swing = WalkSpeed > 0f
            ? Mathf.Sin(_time * 7f) * Mathf.Clamp(WalkSpeed, 0f, 1.5f) * 16f
            : 0f;
        _time += dt * (WalkSpeed > 0f ? 1f : 0f);

        if (_leftArm != null) _leftArm.RotationDegrees = new Vector3(swing, 0f, 0f);
        if (_rightArm != null) _rightArm.RotationDegrees = new Vector3(-swing, 0f, 0f);
        if (_leftLeg != null) _leftLeg.RotationDegrees = new Vector3(swing * 0.6f, 0f, 0f);
        if (_rightLeg != null) _rightLeg.RotationDegrees = new Vector3(-swing * 0.6f, 0f, 0f);
        if (_head != null) _head.RotationDegrees = Vector3.Zero;
    }
}
