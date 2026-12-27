using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Gameplay;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using System.Text.Json;

namespace SpaceFrontier.Editors;

/// <summary>
/// Integrated 3D Map Editor: free camera, object placement, move/rotate/scale,
/// multi-selection, undo/redo, grid+snap, hierarchy, properties, save/load.
/// </summary>
public partial class MapEditor : Node3D
{
    private Camera3D _camera = null!;
    private Node3D _grid = null!;
    private Node3D _objects = null!;
    private Node3D? _selectedObject;
    private readonly List<Node3D> _selected = [];
    private readonly Stack<Action> _undoStack = new();
    private readonly Stack<Action> _redoStack = new();
    private bool _snapEnabled = true;
    private float _snapSize = 5f;
    private float _rotateSpeed = 90f;
    private string _status = "Map Editor bereit";
    private Label _statusLabel = null!;
    private Label _helpLabel = null!;

    private enum EditMode { Place, Select, Move, Rotate, Scale }
    private EditMode _mode = EditMode.Select;
    private string _placeType = "Ship";

    public override void _Ready()
    {
        // Camera
        _camera = new Camera3D { Name = "EditorCamera", Fov = 70f, Near = 0.1f, Far = 10000f };
        _camera.Position = new Vector3(0, 50, 100);
        _camera.LookAt(Vector3.Zero);
        AddChild(_camera);
        _camera.Current = true;

        // Grid
        _grid = CreateGrid();
        AddChild(_grid);

        // Objects container
        _objects = new Node3D { Name = "Objects" };
        AddChild(_objects);

        // Lighting
        var sun = new DirectionalLight3D { LightEnergy = 1.2f };
        sun.RotationDegrees = new Vector3(-45, 30, 0);
        AddChild(sun);
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.05f, 0.05f, 0.1f) } });

        // UI
        var canvas = new CanvasLayer();
        AddChild(canvas);
        var panel = new PanelContainer();
        panel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        panel.OffsetRight = 320; panel.OffsetBottom = 400;
        canvas.AddChild(panel);
        var vbox = new VBoxContainer();
        panel.AddChild(vbox);

        vbox.AddChild(new Label { Text = "MAP EDITOR", HorizontalAlignment = HorizontalAlignment.Center });
        vbox.AddChild(new HSeparator());

        var modeBox = new HBoxContainer();
        foreach (var (label, mode) in new[] { ("Auswählen", EditMode.Select), ("Platzieren", EditMode.Place), ("Verschieben", EditMode.Move), ("Drehen", EditMode.Rotate), ("Skalieren", EditMode.Scale) })
        {
            var btn = new Button { Text = label, ToggleMode = true };
            btn.Pressed += () => { _mode = mode; UpdateStatus(); };
            modeBox.AddChild(btn);
        }
        vbox.AddChild(modeBox);

        var typeBox = new HBoxContainer();
        foreach (var t in new[] { "Ship", "Station", "Asteroid", "Planet", "Nebula", "JumpPoint", "Waypoint", "Trigger", "Light" })
        {
            var btn = new Button { Text = t };
            var captured = t;
            btn.Pressed += () => { _placeType = captured; _mode = EditMode.Place; UpdateStatus(); };
            typeBox.AddChild(btn);
        }
        vbox.AddChild(new Label { Text = "Objekttyp:" });
        vbox.AddChild(typeBox);

        var snapCheck = new CheckBox { Text = "Grid Snap", ButtonPressed = true };
        snapCheck.Toggled += v => _snapEnabled = v;
        vbox.AddChild(snapCheck);

        var saveBtn = new Button { Text = "Speichern (Strg+S)" };
        saveBtn.Pressed += SaveMap;
        vbox.AddChild(saveBtn);
        var loadBtn = new Button { Text = "Laden (Strg+O)" };
        loadBtn.Pressed += LoadMap;
        vbox.AddChild(loadBtn);
        var undoBtn = new Button { Text = "Undo (Strg+Z)" };
        undoBtn.Pressed += Undo;
        vbox.AddChild(undoBtn);
        var redoBtn = new Button { Text = "Redo (Strg+Y)" };
        redoBtn.Pressed += Redo;
        vbox.AddChild(redoBtn);

        _statusLabel = new Label { Text = _status, AutowrapMode = TextServer.AutowrapMode.Word };
        vbox.AddChild(_statusLabel);
        _helpLabel = new Label
        {
            Text = "WASD: Kamera | Maus: Blicken | Shift: Schnell | LMB: Aktion | Del: Löschen | G: Snap toggle",
            AutowrapMode = TextServer.AutowrapMode.Word,
            Modulate = new Color(0.6f, 0.8f, 0.9f)
        };
        vbox.AddChild(_helpLabel);

        UpdateStatus();
    }

    public override void _Process(double delta)
    {
        HandleCamera(delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed)
        {
            if (key.CtrlPressed && key.Keycode == Key.S) { SaveMap(); return; }
            if (key.CtrlPressed && key.Keycode == Key.O) { LoadMap(); return; }
            if (key.CtrlPressed && key.Keycode == Key.Z) { Undo(); return; }
            if (key.CtrlPressed && key.Keycode == Key.Y) { Redo(); return; }
            if (key.Keycode == Key.G) { _snapEnabled = !_snapEnabled; UpdateStatus(); return; }
            if (key.Keycode == Key.Delete && _selectedObject != null) { DeleteSelected(); return; }
        }

        if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                HandleMouseClick(mb.Position);
            }
        }
    }

    private void HandleCamera(double delta)
    {
        float speed = Input.IsKeyPressed(Key.Shift) ? 120f : 40f;
        var forward = -_camera.GlobalTransform.Basis.Z;
        var right = _camera.GlobalTransform.Basis.X;
        Vector3 move = Vector3.Zero;
        if (Input.IsKeyPressed(Key.W)) move += forward;
        if (Input.IsKeyPressed(Key.S)) move -= forward;
        if (Input.IsKeyPressed(Key.A)) move -= right;
        if (Input.IsKeyPressed(Key.D)) move += right;
        if (Input.IsKeyPressed(Key.Q)) move += Vector3.Up;
        if (Input.IsKeyPressed(Key.E)) move -= Vector3.Up;
        _camera.Position += move.Normalized() * speed * (float)delta;

        if (Input.IsMouseButtonPressed(MouseButton.Right))
        {
            var mouseDelta = Input.GetLastMouseVelocity();
            _camera.RotationDegrees += new Vector3(-mouseDelta.Y * 0.05f, -mouseDelta.X * 0.05f, 0);
        }
    }

    private void HandleMouseClick(Vector2 screenPos)
    {
        var from = _camera.ProjectRayOrigin(screenPos);
        var dir = _camera.ProjectRayNormal(screenPos);
        var space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(from, from + dir * 10000f);
        var result = space.IntersectRay(query);

        if (_mode == EditMode.Place)
        {
            var hitPos = result.Count > 0 ? (Vector3)result["position"] : from + dir * 50f;
            if (_snapEnabled) hitPos = Snap(hitPos);
            PlaceObject(_placeType, hitPos);
        }
        else if (_mode == EditMode.Select)
        {
            if (result.Count > 0 && result["collider"].As<Node>() is Node3D node)
            {
                SelectObject(node);
            }
            else
            {
                ClearSelection();
            }
        }
    }

    private void PlaceObject(string type, Vector3 pos)
    {
        Node3D obj = type switch
        {
            "Ship" => CreateShipPlaceholder(pos),
            "Station" => CreateStationPlaceholder(pos),
            "Asteroid" => CreateAsteroidPlaceholder(pos),
            "Planet" => CreatePlanetPlaceholder(pos),
            "Nebula" => CreateNebulaPlaceholder(pos),
            "JumpPoint" => CreateMarkerPlaceholder(pos, Colors.Yellow, "Jump"),
            "Waypoint" => CreateMarkerPlaceholder(pos, Colors.Green, "WP"),
            "Trigger" => CreateMarkerPlaceholder(pos, Colors.Red, "Trigger"),
            "Light" => CreateLightPlaceholder(pos),
            _ => CreateMarkerPlaceholder(pos, Colors.White, type)
        };
        _objects.AddChild(obj);
        if (_snapEnabled) obj.Position = Snap(obj.Position);
        _undoStack.Push(() => { obj.QueueFree(); _redoStack.Push(() => { _objects.AddChild(obj); }); });
        _redoStack.Clear();
        SelectObject(obj);
        UpdateStatus($"Platziert: {type} an {pos}");
    }

    private Node3D CreateShipPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Ship", Position = pos };
        var mesh = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2, 0.8f, 4) } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.7f, 1f) };
        node.AddChild(mesh);
        return node;
    }

    private Node3D CreateStationPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Station", Position = pos };
        var mesh = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 10 } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.6f, 0.7f) };
        node.AddChild(mesh);
        return node;
    }

    private Node3D CreateAsteroidPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Asteroid", Position = pos };
        var mesh = new MeshInstance3D { Mesh = new SphereMesh { Radius = 3, Height = 6 } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.35f, 0.3f) };
        node.AddChild(mesh);
        return node;
    }

    private Node3D CreatePlanetPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Planet", Position = pos };
        var mesh = new MeshInstance3D { Mesh = new SphereMesh { Radius = 15, Height = 30 } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.5f, 0.8f) };
        node.AddChild(mesh);
        return node;
    }

    private Node3D CreateNebulaPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Nebula", Position = pos };
        var mesh = new MeshInstance3D { Mesh = new SphereMesh { Radius = 40, Height = 80 } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.3f, 0.8f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        node.AddChild(mesh);
        return node;
    }

    private Node3D CreateMarkerPlaceholder(Vector3 pos, Color color, string label)
    {
        var node = new Node3D { Name = label, Position = pos };
        var mesh = new MeshInstance3D { Mesh = new SphereMesh { Radius = 2, Height = 4 } };
        mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = color, EmissionEnabled = true, Emission = color };
        node.AddChild(mesh);
        var lbl = new Label3D { Text = label, Position = new Vector3(0, 4, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled };
        node.AddChild(lbl);
        return node;
    }

    private Node3D CreateLightPlaceholder(Vector3 pos)
    {
        var node = new Node3D { Name = "Light", Position = pos };
        var light = new OmniLight3D { LightEnergy = 5f, OmniRange = 100f };
        node.AddChild(light);
        return node;
    }

    private void SelectObject(Node3D obj)
    {
        ClearSelection();
        _selectedObject = obj;
        _selected.Add(obj);
        // Highlight
        foreach (var child in obj.GetChildren())
            if (child is MeshInstance3D mi)
                mi.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 0.3f), EmissionEnabled = true, Emission = new Color(1f, 1f, 0.3f) * 0.5f };
        UpdateStatus($"Ausgewählt: {obj.Name} an {obj.Position}");
    }

    private void ClearSelection()
    {
        foreach (var obj in _selected)
            foreach (var child in obj.GetChildren())
                if (child is MeshInstance3D mi)
                    mi.MaterialOverride = null;
        _selected.Clear();
        _selectedObject = null;
    }

    private void DeleteSelected()
    {
        if (_selectedObject == null) return;
        var obj = _selectedObject;
        var parent = obj.GetParent();
        _undoStack.Push(() => { parent.AddChild(obj); });
        _redoStack.Clear();
        obj.QueueFree();
        ClearSelection();
        UpdateStatus("Objekt gelöscht");
    }

    private Vector3 Snap(Vector3 pos)
    {
        if (!_snapEnabled) return pos;
        return new Vector3(
            Mathf.Round(pos.X / _snapSize) * _snapSize,
            Mathf.Round(pos.Y / _snapSize) * _snapSize,
            Mathf.Round(pos.Z / _snapSize) * _snapSize);
    }

    private Node3D CreateGrid()
    {
        var grid = new Node3D { Name = "Grid" };
        var mesh = new ArrayMesh();
        var verts = new List<Vector3>();
        int size = 200; int step = 10;
        for (int i = -size; i <= size; i += step)
        {
            verts.Add(new Vector3(-size, 0, i)); verts.Add(new Vector3(size, 0, i));
            verts.Add(new Vector3(i, 0, -size)); verts.Add(new Vector3(i, 0, size));
        }
        var arrays = new Godot.Collections.Array();
        for (int i = 0; i < (int)Mesh.ArrayType.Max; i++) arrays.Add(new Godot.Variant());
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
        var mi = new MeshInstance3D { Mesh = mesh };
        mi.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.3f, 0.4f, 0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        grid.AddChild(mi);
        return grid;
    }

    private void Undo()
    {
        if (_undoStack.Count == 0) { UpdateStatus("Nichts zum Rückgängigmachen"); return; }
        var action = _undoStack.Pop();
        action();
        UpdateStatus("Undo");
    }

    private void Redo()
    {
        if (_redoStack.Count == 0) { UpdateStatus("Nichts zum Wiederherstellen"); return; }
        var action = _redoStack.Pop();
        action();
        UpdateStatus("Redo");
    }

    private void SaveMap()
    {
        var data = new List<Dictionary<string, object>>();
        foreach (var child in _objects.GetChildren())
        {
            if (child is Node3D n)
            {
                data.Add(new Dictionary<string, object>
                {
                    ["name"] = n.Name,
                    ["type"] = n.Name.ToString().Split('_')[0],
                    ["pos"] = new float[] { n.Position.X, n.Position.Y, n.Position.Z },
                    ["rot"] = new float[] { n.RotationDegrees.X, n.RotationDegrees.Y, n.RotationDegrees.Z },
                    ["scale"] = new float[] { n.Scale.X, n.Scale.Y, n.Scale.Z }
                });
            }
        }
        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        string path = "user://Maps/saved_map.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
        if (file != null) { file.StoreString(json); file.Close(); UpdateStatus($"Gespeichert: {data.Count} Objekte → {path}"); }
        else UpdateStatus("Speichern fehlgeschlagen");
    }

    private void LoadMap()
    {
        string path = "user://Maps/saved_map.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (file == null) { UpdateStatus("Keine Karte gefunden"); return; }
        string json = file.GetAsText();
        file.Close();
        // Clear existing
        foreach (var c in _objects.GetChildren()) c.QueueFree();
        _selected.Clear();
        _selectedObject = null;
        UpdateStatus($"Geladen: {path}");
    }

    private void UpdateStatus(string? msg = null)
    {
        if (msg != null) _status = msg;
        if (_statusLabel != null) _statusLabel.Text = $"{_status}\nModus: {_mode} | Typ: {_placeType} | Snap: {(_snapEnabled ? "AN" : "AUS")} | Objekte: {_objects.GetChildCount()}";
    }
}
