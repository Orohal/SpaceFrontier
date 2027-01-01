using Godot;

namespace SpaceFrontier.Stations;

/// <summary>
/// Shared player headquarters station (original SPACE FRONTIER design, Babylon-5 atmosphere).
/// Exact requested dimensions (1 unit = 1 meter):
///   Total length (Z): 8,064.5 m
///   Rotating main cylinder diameter: 840 m (radius 420 m)
///   Diameter incl. 4 radiator fins: 1,600 m (fins extend 380 m past hull)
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
    /// <summary>Radius of the centrifuge deck inside the rotating cylinder (gravity generation).</summary>
    public const float GravityModuleRingRadius = MainCylinderRadius - 55f; // 365 m
    public const float FrontSectionLength = TotalLength * 0.20f;   // 1612.90 m
    public const float RotatingLength = TotalLength * 0.55f;       // 4435.475 m
    public const float RearSectionLength = TotalLength * 0.25f;    // 2016.125 m

    public const string RefTexturesFolder = "res://Assets/Textures/StationRefs/";

    // CC0 1.0 PBR textures (see Assets/Textures/Station/CC0/README.md).
    private const string TexHull = "res://Assets/Textures/Station/CC0/hull_basecolor.png";
    private const string TexHullNormal = "res://Assets/Textures/Station/CC0/hull_normal.png";
    private const string TexHullRough = "res://Assets/Textures/Station/CC0/hull_roughness.png";
    private const string TexRib = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string TexRibNormal = "res://Assets/Textures/Station/CC0/rib_normal.png";
    private const string TexRadiator = "res://Assets/Textures/Station/CC0/radiator_basecolor.png";
    private const string TexRadiatorNormal = "res://Assets/Textures/Station/CC0/radiator_normal.png";
    private const string TexFin = "res://Assets/Textures/Station/CC0/radiator_fins_blue.png";
    private const string TexDocking = "res://Assets/Textures/Station/CC0/docking_basecolor.png";
    private const string TexDockingNormal = "res://Assets/Textures/Station/CC0/docking_normal.png";
    private const string TexReactor = "res://Assets/Textures/Station/CC0/rib_basecolor.png";
    private const string TexReactorNormal = "res://Assets/Textures/Station/CC0/rib_normal.png";

    private Node3D? _rotatingCylinder;
    private Node3D? _referencePlanes;
    private float _rotationAngleDeg;
    // 6 deg/s = 1 RPM -> visible centrifuge rotation and ~0.15 g at 365 m deck radius.
    private float _rotationSpeedDeg = 6f;
    private bool _autoRotate = true;
    private bool _showReferencePlanes;

    public Node3D? RotatingMainCylinder => _rotatingCylinder;
    /// <summary>Modules mounted here rotate around Z with the cylinder to generate artificial gravity.</summary>
    public Node3D? GravityModuleMount => _rotatingCylinder;
    /// <summary>Rotations per minute of the gravity drum at the current speed.</summary>
    public float GravityRpm => _rotationSpeedDeg * 60f / 360f;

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
        AddChild(BuildFrontSection());
        _rotatingCylinder = BuildRotatingCylinder();
        AddChild(_rotatingCylinder);
        RotationAngleDegrees = _rotationAngleDeg;
        AddChild(BuildRearSection());
        _referencePlanes = BuildReferencePlanes();
        AddChild(_referencePlanes);
    }

    public override void _Process(double delta)
    {
        if (!_autoRotate) return;
        RotationAngleDegrees = _rotationAngleDeg + (float)(_rotationSpeedDeg * delta);
    }

    private static float D(float distance) => -distance;

    private static Texture2D? LoadTex(string? path) =>
        string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)
            ? null : ResourceLoader.Load<Texture2D>(path);

    // -------------------------------------------------------------------------
    // Front section: docking collar, command sphere, purple accent rings,
    // fusion core glow and C&C bridge fins (non-rotating).
    // -------------------------------------------------------------------------
    private Node3D BuildFrontSection()
    {
        var front = new Node3D { Name = "FrontCommandSection" };

        // Docking bay collar at tip (Z=0) and approach ring.
        front.AddChild(Mesh(new TorusMesh { InnerRadius = 95f, OuterRadius = 130f, Rings = 32, RingSegments = 8 },
            Mat(new Color(0.75f, 0.85f, 0.95f), 0.7f, 0.25f, 0.3f, TexDocking, 3f, 3f, TexDockingNormal, null, "res://Assets/Textures/Station/CC0/docking_ao.png"),
            "DockingCollar", new Vector3(0f, 0f, D(10f)), new Vector3(90f, 0f, 0f)));
        front.AddChild(Mesh(new TorusMesh { InnerRadius = 145f, OuterRadius = 155f, Rings = 32, RingSegments = 6 },
            Mat(new Color(0.25f, 0.85f, 1f), 0.2f, 0.1f, 2.4f),
            "DockingApproachRing", new Vector3(0f, 0f, D(40f)), new Vector3(90f, 0f, 0f)));

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.Tau / 8f;
            front.AddChild(Mesh(new SphereMesh { Radius = 7f, Height = 14f },
                Mat(new Color(0.3f, 0.9f, 1f), 0.1f, 0.1f, 3f),
                $"ApproachBeacon{i + 1}",
                new Vector3(Mathf.Cos(angle) * 150f, Mathf.Sin(angle) * 150f, D(25f))));
        }

        // Forward command sphere: front surface Z=-70 is the rear bulkhead of Landebucht.
        front.AddChild(Mesh(new SphereMesh { Radius = 190f, Height = 380f },
            Mat(new Color(0.32f, 0.58f, 0.82f), 0.45f, 0.35f, 0.02f, TexDocking, 3f, 3f, TexDockingNormal, null, "res://Assets/Textures/Station/CC0/docking_ao.png"),
            "DockingSphere", new Vector3(0f, 0f, D(260f))));

        // Large purple/blue rotating collar around the command sphere (signature accent).
        front.AddChild(Mesh(new TorusMesh { InnerRadius = 175f, OuterRadius = 225f, Rings = 96, RingSegments = 8 },
            Mat(new Color(0.48f, 0.42f, 0.92f), 0.55f, 0.3f, 0.55f, TexRib, 3f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
            "CommandPurpleRing", new Vector3(0f, 0f, D(360f)), new Vector3(90f, 0f, 0f)));

        // Command neck connecting sphere to rotating cylinder.
        const float neckStart = 450f;
        float neckLength = FrontSectionLength - neckStart;
        front.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 120f, BottomRadius = 150f, Height = neckLength, RadialSegments = 64
            }, Mat(new Color(0.42f, 0.46f, 0.56f), 0.55f, 0.4f, 0f, TexHull, 2f, 1f, TexHullNormal, TexHullRough, "res://Assets/Textures/Station/CC0/hull_ao.png"),
            "CommandNeck", new Vector3(0f, 0f, D(neckStart + neckLength * 0.5f)),
            new Vector3(90f, 0f, 0f)));

        // Glowing orange fusion core windows along the forward hub.
        for (int i = 0; i < 3; i++)
        {
            float z = 720f + i * 260f;
            front.AddChild(Mesh(new TorusMesh { InnerRadius = 140f, OuterRadius = 166f, Rings = 40, RingSegments = 8 },
                Mat(new Color(1f, 0.55f, 0.15f), 0.3f, 0.2f, 2.8f),
                $"FusionCoreWindow{i + 1}", new Vector3(0f, 0f, D(z)), new Vector3(90f, 0f, 0f)));
        }

        // C&C bridge fins (non-rotating) with purple accent.
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2f + Mathf.Pi / 4f;
            front.AddChild(Mesh(new BoxMesh { Size = new Vector3(22f, 130f, 260f) },
                Mat(new Color(0.45f, 0.55f, 0.85f), 0.6f, 0.3f, 0.06f, TexRib, 2f, 3f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                $"BridgeFin{i + 1}",
                new Vector3(Mathf.Cos(angle) * 165f, Mathf.Sin(angle) * 165f, D(FrontSectionLength * 0.5f))));
        }

        // Forward bearing / purple hub collar at front/cylinder junction.
        front.AddChild(Mesh(new TorusMesh
            {
                InnerRadius = MainCylinderRadius - 25f, OuterRadius = MainCylinderRadius + 26f,
                Rings = 96, RingSegments = 8
            }, Mat(new Color(0.48f, 0.42f, 0.92f), 0.6f, 0.28f, 0.12f, TexRib, 4f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
            "ForwardBearing", new Vector3(0f, 0f, D(FrontSectionLength)), new Vector3(90f, 0f, 0f)));
        return front;
    }

    // -------------------------------------------------------------------------
    // Rotating main cylinder: segmented hull, green agricultural dome band,
    // red heat-exchanger blocks, 4 tall blue radiator fins (380 m extension).
    // -------------------------------------------------------------------------
    private Node3D BuildRotatingCylinder()
    {
        var cylinder = new Node3D
        {
            Name = "RotatingMainCylinder",
            Position = new Vector3(0f, 0f, D(FrontSectionLength + RotatingLength * 0.5f))
        };
        float halfLen = RotatingLength * 0.5f;

        cylinder.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = MainCylinderRadius, BottomRadius = MainCylinderRadius,
                Height = RotatingLength, RadialSegments = 96
            }, Mat(new Color(0.52f, 0.54f, 0.6f), 0.55f, 0.45f, 0f, TexHull, 6f, 3f, TexHullNormal, TexHullRough, "res://Assets/Textures/Station/CC0/hull_ao.png"),
            "MainHull", Vector3.Zero, new Vector3(90f, 0f, 0f)));

        // Fore and aft grey hull bands with panel seams.
        foreach (var (label, z, h) in new[] { ("ForwardHullBand", halfLen * 0.55f, RotatingLength * 0.32f),
                                              ("AftHullBand", -halfLen * 0.55f, RotatingLength * 0.32f) })
            cylinder.AddChild(Mesh(new CylinderMesh
                {
                    TopRadius = MainCylinderRadius + 4f, BottomRadius = MainCylinderRadius + 4f,
                    Height = h, RadialSegments = 96
                }, Mat(new Color(0.78f, 0.8f, 0.86f), 0.45f, 0.5f, 0f, TexHull, 4f, 2f, TexHullNormal, TexHullRough, "res://Assets/Textures/Station/CC0/hull_ao.png"),
                label, new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));

        // Central green-lit agricultural / habitat dome band with dark lattice ribs.
        const float domeHeight = 640f;
        cylinder.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = MainCylinderRadius + 8f, BottomRadius = MainCylinderRadius + 8f,
                Height = domeHeight, RadialSegments = 96
            }, Mat(new Color(0.3f, 0.85f, 0.35f), 0.1f, 0.2f, 0.35f),
            "AgriculturalDome", Vector3.Zero, new Vector3(90f, 0f, 0f)));
        foreach (float z in new[] { -domeHeight * 0.5f, -domeHeight * 0.25f, 0f, domeHeight * 0.25f, domeHeight * 0.5f })
            cylinder.AddChild(Mesh(new TorusMesh
                {
                    InnerRadius = MainCylinderRadius + 6f, OuterRadius = MainCylinderRadius + 14f,
                    Rings = 96, RingSegments = 6
                }, Mat(new Color(0.32f, 0.36f, 0.42f), 0.7f, 0.35f, 0f, TexRib, 6f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                $"DomeRib{z:F0}", new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        cylinder.AddChild(new OmniLight3D
        {
            Name = "DomeGreenGlow", LightColor = new Color(0.4f, 1f, 0.45f),
            LightEnergy = 12f, OmniRange = 900f
        });

        // Structural hull ribs and purple accent rings.
        for (int i = 1; i < 10; i++)
        {
            float z = -halfLen + RotatingLength * i / 10f;
            bool purple = i is 2 or 8;
            cylinder.AddChild(Mesh(new TorusMesh
                {
                    InnerRadius = MainCylinderRadius + 2f, OuterRadius = MainCylinderRadius + (purple ? 22f : 10f),
                    Rings = 96, RingSegments = 6
                }, purple
                    ? Mat(new Color(0.48f, 0.42f, 0.92f), 0.6f, 0.3f, 0.12f, TexRib, 4f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png")
                    : Mat(new Color(0.72f, 0.76f, 0.82f), 0.8f, 0.3f, 0f, TexRib, 3f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                $"HullRib{i}", new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        }

        // Rows of red heat-exchanger blocks along the upper/lower spine.
        for (int i = 0; i < 8; i++)
        {
            float z = -halfLen * 0.8f + RotatingLength * (i + 0.5f) / 8f;
            if (MathF.Abs(z) < domeHeight * 0.6f) continue;
            foreach (float sign in new[] { 1f, -1f })
                cylinder.AddChild(Mesh(new BoxMesh { Size = new Vector3(90f, 34f, 110f) },
                    Mat(new Color(0.75f, 0.24f, 0.22f), 0.45f, 0.45f, 0.03f, TexRib, 1f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                    $"HeatExchanger_{i}_{sign}", new Vector3(0f, sign * (MainCylinderRadius + 18f), z)));
        }

        // 4 tall tapered blue radiator fins, arranged as 2 pairs (+Y/-Y at fore/aft),
        // each extending exactly 380 m past the hull -> 1,600 m total diameter.
        var finMaterial = Mat(new Color(0.7f, 0.88f, 1f), 0.45f, 0.3f, 0.22f, TexFin, 2f, 5f, TexRadiatorNormal, null, "res://Assets/Textures/Station/CC0/radiator_ao.png");
        var finEdgeMaterial = Mat(new Color(0.35f, 0.85f, 1f), 0.2f, 0.1f, 1.6f);
        int finIndex = 0;
        foreach (float zOff in new[] { -halfLen * 0.48f, halfLen * 0.48f })
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                finIndex++;
                var fin = new Node3D
                {
                    Name = $"RadiatorWing{finIndex}",
                    Position = new Vector3(0f, sign * MainCylinderRadius, zOff),
                    RotationDegrees = new Vector3(0f, 0f, sign > 0 ? 0f : 180f)
                };
                // Root section (wider chord) + tapered tip section.
                fin.AddChild(Mesh(new BoxMesh { Size = new Vector3(24f, RadiatorExtension * 0.62f, 340f) },
                    finMaterial, "RootBlade", new Vector3(0f, RadiatorExtension * 0.31f, 0f)));
                fin.AddChild(Mesh(new BoxMesh { Size = new Vector3(16f, RadiatorExtension * 0.38f, 220f) },
                    finMaterial, "TipBlade", new Vector3(0f, RadiatorExtension * 0.81f, 0f)));
                fin.AddChild(Mesh(new BoxMesh { Size = new Vector3(4f, RadiatorExtension * 0.96f, 8f) },
                    finEdgeMaterial, "LeadingEdge", new Vector3(11f, RadiatorExtension * 0.5f, 145f)));
                cylinder.AddChild(fin);
            }
        }

        // Fore and aft bearing rings.
        foreach (var (label, z) in new[] { ("ForeBearing", -halfLen), ("AftBearing", halfLen) })
            cylinder.AddChild(Mesh(new TorusMesh
                {
                    InnerRadius = MainCylinderRadius - 25f, OuterRadius = MainCylinderRadius + 26f,
                    Rings = 96, RingSegments = 8
                }, Mat(new Color(0.48f, 0.42f, 0.92f), 0.6f, 0.28f, 0.12f, TexRib, 4f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                label, new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f)));
        // Chamfered joint collars and surface greebling break up primitive silhouettes.
        StationDetail.AddChamferJoint(cylinder, "ForeJoint", MainCylinderRadius + 10f, -halfLen);
        StationDetail.AddChamferJoint(cylinder, "AftJoint", MainCylinderRadius + 10f, halfLen);
        StationDetail.AddHullGreebles(cylinder, MainCylinderRadius + 4f, halfLen * 0.86f, 12);
        // CC0 Kenney structural modules scaled up as exterior hull equipment.
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6f + 0.4f;
            float z = -halfLen * 0.75f + i * halfLen * 0.3f;
            StationDetail.AddKenneyProp(cylinder, i % 2 == 0 ? "structure" : "structure-panel",
                new Vector3(Mathf.Cos(a) * (MainCylinderRadius + 6f), Mathf.Sin(a) * (MainCylinderRadius + 6f), z),
                Mathf.RadToDeg(a) + 90f, 32f);
        }

        return cylinder;
    }

    // -------------------------------------------------------------------------
    // Rear section: large purple collar, open truss framework, reactor glow,
    // and cylindrical end cap with blue engine ring.
    // -------------------------------------------------------------------------
    private Node3D BuildRearSection()
    {
        var rear = new Node3D
        {
            Name = "RearReactorSection",
            Position = new Vector3(0f, 0f, D(FrontSectionLength + RotatingLength))
        };
        float len = RearSectionLength;

        rear.AddChild(Mesh(new TorusMesh
            {
                InnerRadius = MainCylinderRadius - 25f, OuterRadius = MainCylinderRadius + 28f,
                Rings = 96, RingSegments = 8
            }, Mat(new Color(0.48f, 0.42f, 0.92f), 0.6f, 0.28f, 0.12f, TexRib, 4f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
            "RearPurpleCollar", new Vector3(0f, 0f, D(40f)), new Vector3(90f, 0f, 0f)));

        // Exposed central reactor core.
        rear.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 150f, BottomRadius = 150f, Height = len * 0.72f, RadialSegments = 64
            }, Mat(new Color(0.35f, 0.38f, 0.45f), 0.6f, 0.4f, 0f, TexHull, 3f, 2f, TexHullNormal, TexHullRough, "res://Assets/Textures/Station/CC0/hull_ao.png"),
            "ReactorCore", new Vector3(0f, 0f, D(len * 0.38f)), new Vector3(90f, 0f, 0f)));

        // 4 open truss booms + cross-braces.
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2f + Mathf.Pi / 4f;
            float x = Mathf.Cos(a) * 250f, y = Mathf.Sin(a) * 250f;
            rear.AddChild(Mesh(new BoxMesh { Size = new Vector3(26f, 26f, len * 0.82f) },
                Mat(new Color(0.42f, 0.46f, 0.55f), 0.65f, 0.35f, 0f, TexReactor, 1f, 6f, TexReactorNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                $"TrussBoom{i + 1}", new Vector3(x, y, D(len * 0.44f))));
        }
        for (int i = 0; i < 6; i++)
        {
            float z = 160f + i * (len * 0.68f / 6f);
            rear.AddChild(Mesh(new TorusMesh { InnerRadius = 236f, OuterRadius = 262f, Rings = 32, RingSegments = 6 },
                Mat(new Color(0.5f, 0.55f, 0.65f), 0.7f, 0.3f, 0f, TexRib, 3f, 1f, TexRibNormal, null, "res://Assets/Textures/Station/CC0/rib_ao.png"),
                $"TrussRing{i + 1}", new Vector3(0f, 0f, D(z)), new Vector3(90f, 0f, 0f)));
        }

        // Glowing fusion exhaust bands near the aft end.
        rear.AddChild(Mesh(new TorusMesh { InnerRadius = 155f, OuterRadius = 195f, Rings = 40, RingSegments = 8 },
            Mat(new Color(1f, 0.6f, 0.18f), 0.2f, 0.1f, 3f),
            "FusionExhaust", new Vector3(0f, 0f, D(len * 0.76f)), new Vector3(90f, 0f, 0f)));

        // Aft end cap cylinder and blue engine ring at exact total length.
        rear.AddChild(Mesh(new CylinderMesh
            {
                TopRadius = 205f, BottomRadius = 185f, Height = len * 0.24f, RadialSegments = 64
            }, Mat(new Color(0.4f, 0.44f, 0.54f), 0.6f, 0.35f, 0f, TexDocking, 3f, 2f, TexDockingNormal, null, "res://Assets/Textures/Station/CC0/docking_ao.png"),
            "AftEndCap", new Vector3(0f, 0f, D(len * 0.88f)), new Vector3(90f, 0f, 0f)));
        rear.AddChild(Mesh(new TorusMesh { InnerRadius = 150f, OuterRadius = 195f, Rings = 40, RingSegments = 8 },
            Mat(new Color(0.25f, 0.85f, 1f), 0.2f, 0.1f, 2.5f),
            "MainEngineRing", new Vector3(0f, 0f, D(len - 25f)), new Vector3(90f, 0f, 0f)));
        StationDetail.AddChamferJoint(rear, "RearCapJoint", 195f, D(len * 0.88f));
        return rear;
    }

    /// <summary>
    /// Three orthographic alignment planes: profile (side elevation), plan (top-down), front.
    /// </summary>
    private Node3D BuildReferencePlanes()
    {
        var planes = new Node3D { Name = "ReferencePlanes", Visible = _showReferencePlanes };

        AddPlane(planes, "ProfileView", "profile.png",
            new Vector3(MainCylinderRadius + 500f, 0f, D(TotalLength * 0.5f)),
            new Vector3(0f, 90f, 0f), new Vector2(TotalLength, RadiatorOuterDiameter));
        AddPlane(planes, "PlanView", "plan.png",
            new Vector3(0f, RadiatorTipRadius + 250f, D(TotalLength * 0.5f)),
            new Vector3(90f, 0f, 0f), new Vector2(RadiatorOuterDiameter, TotalLength));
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

    private static StandardMaterial3D Mat(Color color, float metallic = 0.5f,
        float roughness = 0.4f, float emission = 0f, string? texturePath = null,
        float uvX = 1f, float uvY = 1f, string? normalPath = null, string? roughnessPath = null,
        string? aoPath = null) => new()
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness,
            EmissionEnabled = emission > 0f,
            Emission = color * emission,
            Uv1Scale = new Vector3(uvX, uvY, 1f),
            AlbedoTexture = LoadTex(texturePath),
            NormalTexture = LoadTex(normalPath),
            RoughnessTexture = LoadTex(roughnessPath),
            AOTexture = LoadTex(aoPath),
            AOLightAffect = aoPath is null ? 0f : 0.75f
        };
}
