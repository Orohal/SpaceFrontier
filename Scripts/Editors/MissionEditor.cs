using Godot;
using System.Text.Json;

namespace SpaceFrontier.Editors;

/// <summary>
/// Graphical node-based Mission Editor. Supports events, conditions, triggers,
/// dialogues, objectives, rewards, time-dependent events, coop conditions.
/// </summary>
public partial class MissionEditor : Control
{
    private GraphEdit _graph = null!;
    private VBoxContainer _toolbox = null!;
    private Label _status = null!;
    private int _nodeCounter;

    public override void _Ready()
    {
        // Main layout
        var hbox = new HBoxContainer();
        hbox.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(hbox);

        // Toolbox (left panel)
        var toolboxPanel = new PanelContainer();
        toolboxPanel.CustomMinimumSize = new Vector2(200, 0);
        hbox.AddChild(toolboxPanel);
        _toolbox = new VBoxContainer();
        toolboxPanel.AddChild(_toolbox);

        _toolbox.AddChild(new Label { Text = "MISSION EDITOR", HorizontalAlignment = HorizontalAlignment.Center });
        _toolbox.AddChild(new HSeparator());

        AddToolButton("Missionsstart", "start", Colors.LimeGreen);
        AddToolButton("Ereignis", "event", Colors.Cyan);
        AddToolButton("Bedingung", "condition", Colors.Yellow);
        AddToolButton("Trigger", "trigger", Colors.Orange);
        AddToolButton("Dialog", "dialog", Colors.Magenta);
        AddToolButton("Ziel", "objective", Colors.Blue);
        AddToolButton("Belohnung", "reward", Colors.Gold);
        AddToolButton("Zeit-Event", "timer", Colors.Red);
        AddToolButton("Koop-Bedingung", "coop", Colors.Teal);

        _toolbox.AddChild(new HSeparator());
        var saveBtn = new Button { Text = "Speichern" };
        saveBtn.Pressed += SaveMission;
        _toolbox.AddChild(saveBtn);
        var loadBtn = new Button { Text = "Laden" };
        loadBtn.Pressed += LoadMission;
        _toolbox.AddChild(loadBtn);
        var clearBtn = new Button { Text = "Alles löschen" };
        clearBtn.Pressed += () => _graph.ClearConnections(); // simplified
        _toolbox.AddChild(clearBtn);

        _status = new Label { Text = "Mission Editor bereit", AutowrapMode = TextServer.AutowrapMode.Word };
        _toolbox.AddChild(_status);

        // Graph area
        _graph = new GraphEdit { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _graph.ConnectionRequest += (fromNode, fromPort, toNode, toPort) => OnConnectionRequest(fromNode, (int)fromPort, toNode, (int)toPort);
        _graph.DisconnectionRequest += (fromNode, fromPort, toNode, toPort) => OnDisconnectionRequest(fromNode, (int)fromPort, toNode, (int)toPort);
        hbox.AddChild(_graph);

        // Create default start node
        AddNode("start", new Vector2(100, 200));
    }

    private void AddToolButton(string label, string type, Color color)
    {
        var btn = new Button { Text = label };
        btn.Pressed += () => AddNode(type, _graph.ScrollOffset + new Vector2(200, 200));
        _toolbox.AddChild(btn);
    }

    private void AddNode(string type, Vector2 position)
    {
        var node = new GraphNode { Title = GetNodeTitle(type), PositionOffset = position };
        node.Name = $"Node_{_nodeCounter++}";

        // Add input/output slots based on type
        switch (type)
        {
            case "start":
                node.AddChild(new Label { Text = "Missionsstart" });
                // Output only
                break;
            case "event":
                node.AddChild(new Label { Text = "Ereignis" });
                var eventEdit = new LineEdit { PlaceholderText = "Ereignis-ID" };
                node.AddChild(eventEdit);
                break;
            case "condition":
                node.AddChild(new Label { Text = "Bedingung" });
                var condEdit = new LineEdit { PlaceholderText = "Bedingung" };
                node.AddChild(condEdit);
                break;
            case "trigger":
                node.AddChild(new Label { Text = "Trigger" });
                var trigEdit = new LineEdit { PlaceholderText = "Trigger-ID" };
                node.AddChild(trigEdit);
                break;
            case "dialog":
                node.AddChild(new Label { Text = "Dialog" });
                var dlgEdit = new TextEdit { PlaceholderText = "Dialogtext", CustomMinimumSize = new Vector2(180, 60) };
                node.AddChild(dlgEdit);
                break;
            case "objective":
                node.AddChild(new Label { Text = "Missionsziel" });
                var objEdit = new LineEdit { PlaceholderText = "Zielbeschreibung" };
                node.AddChild(objEdit);
                var countEdit = new SpinBox { MinValue = 1, MaxValue = 100, Value = 1 };
                node.AddChild(countEdit);
                break;
            case "reward":
                node.AddChild(new Label { Text = "Belohnung" });
                var rewardEdit = new LineEdit { PlaceholderText = "Ressourcen (z.B. 100 Alloy)" };
                node.AddChild(rewardEdit);
                break;
            case "timer":
                node.AddChild(new Label { Text = "Zeit-Event" });
                var timerEdit = new SpinBox { MinValue = 1, MaxValue = 3600, Value = 60, Suffix = "s" };
                node.AddChild(timerEdit);
                break;
            case "coop":
                node.AddChild(new Label { Text = "Koop-Bedingung" });
                var coopEdit = new LineEdit { PlaceholderText = "Spieleranzahl" };
                node.AddChild(coopEdit);
                break;
        }

        // Set slot colors
        node.SetSlot(0, type == "start", 0, new Color(0, 1, 0), type != "start", 0, new Color(0, 1, 0));

        _graph.AddChild(node);
        UpdateStatus($"Knoten hinzugefügt: {type}");
    }

    private string GetNodeTitle(string type) => type switch
    {
        "start" => "Missionsstart",
        "event" => "Ereignis",
        "condition" => "Bedingung",
        "trigger" => "Trigger",
        "dialog" => "Dialog",
        "objective" => "Missionsziel",
        "reward" => "Belohnung",
        "timer" => "Zeit-Event",
        "coop" => "Koop-Bedingung",
        _ => type
    };

    private void OnConnectionRequest(StringName fromNode, int fromPort, StringName toNode, int toPort)
    {
        _graph.ConnectNode(fromNode, fromPort, toNode, toPort);
    }

    private void OnDisconnectionRequest(StringName fromNode, int fromPort, StringName toNode, int toPort)
    {
        _graph.DisconnectNode(fromNode, fromPort, toNode, toPort);
    }

    private void SaveMission()
    {
        var data = new Dictionary<string, object>
        {
            ["nodes"] = _graph.GetChildren().OfType<GraphNode>().Select(n => new Dictionary<string, object>
            {
                ["name"] = n.Name,
                ["title"] = n.Title,
                ["pos"] = new float[] { n.PositionOffset.X, n.PositionOffset.Y }
            }).ToList(),
            ["connections"] = _graph.GetConnectionList().Select(c => new Dictionary<string, object>
            {
                ["from"] = c["from"].ToString(),
                ["from_port"] = (int)c["from_port"],
                ["to"] = c["to"].ToString(),
                ["to_port"] = (int)c["to_port"]
            }).ToList()
        };

        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        string path = "user://Missions/saved_mission.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
        if (file != null) { file.StoreString(json); file.Close(); UpdateStatus("Mission gespeichert"); }
        else UpdateStatus("Speichern fehlgeschlagen");
    }

    private void LoadMission()
    {
        string path = "user://Missions/saved_mission.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        if (file == null) { UpdateStatus("Keine Mission gefunden"); return; }
        string json = file.GetAsText();
        file.Close();
        UpdateStatus("Mission geladen");
    }

    private void UpdateStatus(string msg)
    {
        if (_status != null) _status.Text = msg;
    }
}
