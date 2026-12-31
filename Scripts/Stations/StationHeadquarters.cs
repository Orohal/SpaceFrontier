using Godot;

namespace SpaceFrontier.Stations;

/// <summary>
/// Shared player headquarters station (original SPACE FRONTIER design, Babylon-5 atmosphere).
/// Exact requested dimensions (1 unit = 1 meter):
///   Total length (Z): 8,064.5 m
///   Rotating main cylinder diameter: 840 m (radius 420 m)
///   Diameter incl. 4 radiator wings: 1,600 m (wings extend 380 m past hull)
///   Sections: front docking/C&amp;C 20% (1,612.90 m),
///             rotating cylinder 55% (4,435.475 m),
///             rear fusion reactor truss 25% (2,016.125 m)
/// The docking tip is at local Z = 0; the station extends along -Z toward -8,064.5 m.
/// RotatingMainCylinder is a separate Node3D that rotates about its own longitudinal
/// Z axis independently of the non-rotating front docking sphere and aft reactor truss.
/// </summary>
[Tool]
public partial class StationHeadquarters : Node3D
{
    public const float TotalLength = 8064.5f;
    public const float MainCylinderDiameter = 840f;
    public const float MainCylinderRadius = MainCylinderDiameter / 2f;
    public const float RadiatorOuterDiameter = 1600f;
    public const float RadiatorTipRadius = RadiatorOuterDiameter / 2f;
    public const float RadiatorExtension = RadiatorTipRadius - MainCylinderRadius; // 380 m
    public const float FrontSectionLength = TotalLength * 0.20f;   // 1612.90 m
    public const float RotatingLength = TotalLength * 0.55f;       // 4435.475 m
    public const float RearSectionLength = TotalLength * 0.25f;    // 2016.125 m

    public const string RefTexturesFolder = "res://Assets/Textures/StationRefs/";

    private Node3D? _rotatingCylinder;
    private Node3D? _referencePlanes;
    private float _rotationAngleDeg;
    private float _rotationSpeedDeg = 0.12f;
    private bool _autoRotate = true;
    private bool _showReferencePlanes;

    /// <summary>Separate rotating assembly (hull + 4 radiator fins).</summary>
    public Node3D? RotatingMainCylinder => _rotatingCylinder;

    /// <summary>Rotation angle of the main cylinder about the station's longitudinal Z axis.</summary>
    [Export] public float RotationAngleDegrees
    {
        get => _rotationAngleDeg;
        set
        {
            _rotationAngleDeg = value;
            if (_rotatingCylinder != null)
                _rotatingCylinder.RotationDegrees = new Vector3(0f, 0f, _rotationAngleDeg);
        }
    }

    [Export(PropertyHint.Range, "0,360,0.1")] public float RotationSpeedDegreesPerSecond
    {
        get => _rotationSpeedDeg;
        set => _rotationSpeedDeg = value;
    }

    [Export] public bool AutoRotate
    {
        get => _autoRotate;
        set => _autoRotate = value;
    }

    [Export] public bool ShowReferencePlanes
    {
        get => _showReferencePlanes;
        set { _showReferencePlanes = value; if (_referencePlanes != null) _referencePlanes.Visible = value; }
    }

    public override void _Ready()
    {
        Name = "StationHQ";

        // Front section: docking bay, command sphere and neck (non-rotating).
        AddChild(BuildFrontSection());

        // Rotating main cylinder with 4 radiator wings (independent mesh assembly).
        _rotatingCylinder = BuildRotatingCylinder();
        AddChild(_rotatingCylinder);
        RotationAngleDegrees = _rotationAngleDeg;

        // Aft section: fusion reactor truss and booms (non-rotating).
        AddChild(BuildRearSection());

        // Optional orthographic reference image planes (profile, plan, front).
        _referencePlanes = BuildReferencePlanes();
        AddChild(_referencePlanes);
    }

    public override void _Process(double delta)
    {
        if (!_autoRotate) return;
        RotationAngleDegrees = _rotationAngleDeg + (float)(_rotationSpeedDeg * delta);
    }

    /// <summary>Depth helper: station extends toward -Z from the docking tip.</summary>
    private static float D(float distance) => -distance;

    private Node3D BuildFrontSection()
    {
        var front = new Node3D { Name = "FrontCommandSection" };

        // Docking bay collar at the tip (Z = 0), facing approaching ships (+Z).
        var collar = Mesh(new TorusMesh { InnerRadius = 95f, OuterRadius = 130f, Rings = 32, RingSegments = 8 },
            Mat(new Color(0.75f, 0.85f, 0.95f), 0.7f, 0.25f, 0.3f, TexDocking, 3f, 3f, TexDockingNormal),
            "DockingCollar", new Vector3(0f, 0f, D(10f)), new Vector3(90f, 0f, 0f));
        front.AddChild(collar);

        // Illuminated approach ring and guide beacons.
        var approachRing = Mesh(new TorusMesh { InnerRadius = 145f, OuterRadius = 155f, Rings = 32, RingSegments = 6 },
            Mat(new Color(0.25f, 0.85f, 1f), 0.2f, 0.1f, 2.4f),
            "DockingApproachRing", new Vector3(0f, 0f, D(40f)), new Vector3(90f, 0f, 0f));
        front.AddChild(approachRing);

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.Tau / 8f;
            front.AddChild(Mesh(new SphereMesh { Radius = 7f, Height = 14f },
                Mat(new Color(0.3f, 0.9f, 1f), 0.1f, 0.1f, 3f),
                $"ApproachBeacon{i + 1}",
                new Vector3(Mathf.Cos(angle) * 150f, Mathf.Sin(angle) * 150f, D(25f))));
        }

        // Forward command sphere (radius 190 m, center at Z = -260 m): its front surface
        // at Z = -70 m forms the rear bulkhead of the open Landebucht (Z = +20 .. -70).
        front.AddChild(Mesh(new SphereMesh { Radius = 190f, Height = 380f },
            Mat(new Color(0.32f, 0.58f, 0.82f), 0.45f, 0.35f, 0.12f, TexDocking, 6f, 6f, TexDockingNormal),
            "DockingSphere", new Vector3(0f, 0f, D(260f))));

        // Command neck connecting sphere to rotating cylinder.
        const float neckStart = 450f;
        float neckLength = FrontSectionLength - neckStart;
        front.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 120f, BottomRadius = 150f, Height = neckLength, RadialSegments = 24
            }, Mat(new Color(0.28f, 0.42f, 0.58f), 0.5f, 0.4f, 0f, TexHull, 4f, 2f, TexHullNormal, TexHullRough),
            "CommandNeck", new Vector3(0f, 0f, D(neckStart + neckLength * 0.5f)),
            new Vector3(90f, 0f, 0f)));

        // C&C bridge fins (non-rotating).
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2f + Mathf.Pi / 4f;
            front.AddChild(Mesh(new BoxMesh { Size = new Vector3(22f, 130f, 260f) },
                Mat(new Color(0.2f, 0.65f, 0.9f), 0.6f, 0.3f, 0.4f, TexRib, 2f, 3f, TexRibNormal),
                $"BridgeFin{i + 1}",
                new Vector3(Mathf.Cos(angle) * 165f, Mathf.Sin(angle) * 165f, D(FrontSectionLength * 0.5f))));
        }

        // Forward rotating bearing collar at front/cylinder junction.
        front.AddChild(Mesh(new TorusMesh
            {
                InnerRadius = MainCylinderRadius - 20f, OuterRadius = MainCylinderRadius + 12f,
                Rings = 48, RingSegments = 8
            }, Mat(new Color(0.65f, 0.7f, 0.78f), 0.8f, 0.25f, 0f, TexHull, 4f, 1f, TexHullNormal),
            "ForwardBearing", new Vector3(0f, 0f, D(FrontSectionLength)), new Vector3(90f, 0f, 0f)));
        return front;
    }

    private Node3D BuildRotatingCylinder()
    {
        var cylinder = new Node3D
        {
            Name = "RotatingMainCylinder",
            Position = new Vector3(0f, 0f, D(FrontSectionLength + RotatingLength * 0.5f))
        };
        float halfLen = RotatingLength * 0.5f;

        // Main hull: 840 m diameter, 4,435.475 m long (axis = local Z).
        cylinder.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = MainCylinderRadius, BottomRadius = MainCylinderRadius,
                Height = RotatingLength, RadialSegments = 48
            }, Mat(new Color(0.42f, 0.45f, 0.5f), 0.55f, 0.45f, 0f, TexHull, 12f, 6f, TexHullNormal, TexHullRough),
            "MainHull", Vector3.Zero, new Vector3(90f, 0f, 0f)));

        // Four color-coded sector bands (Red, Green, Grey, Brown).
        // Ordered rear -> front so front-to-rear along the station reads Red, Green, Grey, Brown.
        Color[] sectorColors =
        [
            new(0.62f, 0.46f, 0.30f), // Brown sector (aft)
            new(0.62f, 0.64f, 0.68f), // Grey sector
            new(0.24f, 0.72f, 0.38f), // Green sector
            new(0.78f, 0.24f, 0.24f)  // Red sector (forward)
        ];
        for (int i = 0; i < 4; i++)
        {
            float z = -halfLen + RotatingLength * (i + 0.5f) / 4f;
            cylinder.AddChild(Mesh(new CylinderMesh
                {
                    TopRadius = MainCylinderRadius + 4f, BottomRadius = MainCylinderRadius + 4f,
                    Height = RotatingLength / 4f - 14f, RadialSegments = 48
                }, Mat(sectorColors[i], 0.45f, 0.5f, 0.08f, TexHull, 8f, 4f, TexHullNormal, TexHullRough), $"SectorBand{i + 1}",
                new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        }

        // Structural hull ribs for scale readability.
        for (int i = 1; i < 8; i++)
        {
            float z = -halfLen + RotatingLength * i / 8f;
            cylinder.AddChild(Mesh(new TorusMesh
                {
                    InnerRadius = MainCylinderRadius + 2f, OuterRadius = MainCylinderRadius + 9f,
                    Rings = 48, RingSegments = 6
                }, Mat(new Color(0.72f, 0.76f, 0.82f), 0.8f, 0.3f, 0f, TexRib, 6f, 1f, TexRibNormal),
                $"HullRib{i}", new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        }

        // 4 large radiator wings: 380 m extension beyond hull -> 1,600 m total diameter.
        float wingCenterRadius = MainCylinderRadius + RadiatorExtension * 0.5f; // 610 m
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2f;
            float cx = Mathf.Cos(angle) * wingCenterRadius;
            float cy = Mathf.Sin(angle) * wingCenterRadius;
            cylinder.AddChild(Mesh(new BoxMesh
                {
                    Size = new Vector3(RadiatorExtension, 18f, RotatingLength * 0.62f)
                }, Mat(new Color(0.22f, 0.28f, 0.36f), 0.7f, 0.3f, 0.12f, TexRadiator, 6f, 20f, TexRadiatorNormal),
                $"RadiatorWing{i + 1}", new Vector3(cx, cy, 0f),
                new Vector3(0f, 0f, Mathf.RadToDeg(angle))));

            // Radiator leading-edge glow to make the wings legible from a distance.
            cylinder.AddChild(Mesh(new BoxMesh
                {
                    Size = new Vector3(RadiatorExtension * 0.96f, 4f, 8f)
                }, Mat(new Color(0.3f, 0.75f, 1f), 0.2f, 0.1f, 1.8f),
                $"RadiatorEdgeGlow{i + 1}",
                new Vector3(Mathf.Cos(angle) * wingCenterRadius, Mathf.Sin(angle) * wingCenterRadius,
                    RotatingLength * 0.31f),
                new Vector3(0f, 0f, Mathf.RadToDeg(angle))));
        }

        // Fore and aft bearing rings.
        foreach (var (label, z) in new[] { ("ForeBearing", -halfLen), ("AftBearing", halfLen) })
            cylinder.AddChild(Mesh(new TorusMesh
                {
                    InnerRadius = MainCylinderRadius - 20f, OuterRadius = MainCylinderRadius + 12f,
                    Rings = 48, RingSegments = 8
                }, Mat(new Color(0.65f, 0.7f, 0.78f), 0.8f, 0.25f, 0f, TexHull, 4f, 1f, TexHullNormal),
                label, new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        return cylinder;
    }

    private Node3D BuildRearSection()
    {
        var rear = new Node3D
        {
            Name = "RearReactorSection",
            Position = new Vector3(0f, 0f, D(FrontSectionLength + RotatingLength))
        };
        float midZ = RearSectionLength * 0.5f;

        // Reactor truss (tapers toward the engine cluster).
        rear.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 270f, BottomRadius = 190f, Height = RearSectionLength * 0.55f,
                RadialSegments = 24
            }, Mat(new Color(0.32f, 0.36f, 0.42f), 0.6f, 0.4f, 0f, TexReactor, 4f, 4f, TexReactorNormal),
            "ReactorTruss", new Vector3(0f, 0f, D(RearSectionLength * 0.275f)),
            new Vector3(90f, 0f, 0f)));

        // 4 fusion reactor booms.
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2f + Mathf.Pi / 4f;
            float x = Mathf.Cos(angle) * 285f;
            float y = Mathf.Sin(angle) * 285f;
            rear.AddChild(Mesh(new BoxMesh { Size = new Vector3(70f, 70f, RearSectionLength * 0.8f) },
                Mat(new Color(0.25f, 0.3f, 0.38f), 0.65f, 0.35f, 0f, TexReactor, 2f, 6f, TexReactorNormal),
                $"ReactorBoom{i + 1}", new Vector3(x, y, D(midZ))));
            rear.AddChild(Mesh(new SphereMesh { Radius = 48f, Height = 96f },
                Mat(new Color(0.2f, 0.85f, 1f), 0.2f, 0.1f, 3f),
                $"FusionGlow{i + 1}", new Vector3(x, y, D(RearSectionLength * 0.9f))));
        }

        // Main fusion engine cluster at the aft tip (Z = -8,064.5 m).
        rear.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 150f, BottomRadius = 210f, Height = 260f, RadialSegments = 24
            }, Mat(new Color(0.2f, 0.9f, 1f), 0.2f, 0.1f, 2.5f),
            "MainEngineGlow", new Vector3(0f, 0f, D(RearSectionLength - 130f)),
            new Vector3(90f, 0f, 0f)));
        return rear;
    }

    /// <summary>
    /// Three orthographic alignment planes: profile (side elevation), plan (top-down), front.
    /// Place profile.png, plan.png and front.png in Assets/Textures/StationRefs/ and toggle
    /// ShowReferencePlanes (F6) to align geometry against external blueprints.
    /// </summary>
    private Node3D BuildReferencePlanes()
    {
        var planes = new Node3D { Name = "ReferencePlanes", Visible = _showReferencePlanes };

        // Profile view: vertical X0 / YZ plane beside the station, length along Z.
        AddPlane(planes, "ProfileView", "profile.png",
            new Vector3(MainCylinderRadius + 500f, 0f, D(TotalLength * 0.5f)),
            new Vector3(0f, 90f, 0f), new Vector2(TotalLength, RadiatorOuterDiameter));

        // Plan view: horizontal XZ plane above the station, length along Z, span along X.
        AddPlane(planes, "PlanView", "plan.png",
            new Vector3(0f, RadiatorTipRadius + 250f, D(TotalLength * 0.5f)),
            new Vector3(90f, 0f, 0f), new Vector2(RadiatorOuterDiameter, TotalLength));

        // Front view: XY plane at the docking tip, facing approaching ships (+Z).
        AddPlane(planes, "FrontView", "front.png",
            new Vector3(0f, 0f, 120f), Vector3.Zero,
            new Vector2(RadiatorOuterDiameter, RadiatorOuterDiameter));
        return planes;
    }

    private static void AddPlane(Node3D parent, string name, string fileName,
        Vector3 position, Vector3 rotation, Vector2 size)
    {
        string texturePath = RefTexturesFolder + fileName;
        var material = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 1f, 1f, 0.85f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.2f, 0.35f, 0.5f)
        };
        if (ResourceLoader.Exists(texturePath))
            material.AlbedoTexture = ResourceLoader.Load<Texture2D>(texturePath);

        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Position = position,
            RotationDegrees = rotation,
            Mesh = new PlaneMesh { Size = size },
            MaterialOverride = material
        });
    }

    private static MeshInstance3D Mesh(Mesh mesh, StandardMaterial3D material, string name,
        Vector3 position, Vector3? rotation = null) => new()
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
            RotationDegrees = rotation ?? Vector3.Zero
        };

    // CC0 1.0 PBR textures from 3d.freegameui.net (see Assets/Textures/Station/CC0/README.md).
    private const string TexHull = "res://Assets/Textures/Station/CC0/hull_basecolor.png";
    private const string TexHullNormal = "res://Assets/Textures/Station/CC0/hull_normal.png";
    private const string TexHullRough = "res://Assets/Textures/Station/CC0/hull_roughness.png";
    private const string TexRib = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string TexRibNormal = "res://Assets/Textures/Station/CC0/rib_normal.png";
    private const string TexRadiator = "res://Assets/Textures/Station/CC0/radiator_basecolor.png";
    private const string TexRadiatorNormal = "res://Assets/Textures/Station/CC0/radiator_normal.png";
    private const string TexDocking = "res://Assets/Textures/Station/CC0/docking_basecolor.png";
    private const string TexDockingNormal = "res://Assets/Textures/Station/CC0/docking_normal.png";
    private const string TexReactor = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string TexReactorNormal = "res://Assets/Textures/Station/CC0/rib_normal.png";

    private static Texture2D? LoadTex(string? path) =>
        string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)
            ? null : ResourceLoader.Load<Texture2D>(path);

    private static StandardMaterial3D Mat(Color color, float metallic = 0.5f,
        float roughness = 0.4f, float emission = 0f, string? texturePath = null,
        float uvX = 1f, float uvY = 1f, string? normalPath = null, string? roughnessPath = null) => new()
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness,
            EmissionEnabled = emission > 0f,
            Emission = color * emission,
            Uv1Scale = new Vector3(uvX, uvY, 1f),
            AlbedoTexture = LoadTex(texturePath),
            NormalTexture = LoadTex(normalPath),
            RoughnessTexture = LoadTex(roughnessPath)
        };
}
