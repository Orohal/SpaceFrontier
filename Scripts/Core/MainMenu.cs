using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Networking;

namespace SpaceFrontier.Core;

/// <summary>Sci-fi main menu: solo/host, join by IP, port, player name, lobby status.</summary>
public partial class MainMenu : Control
{
    private LineEdit _nameEdit = null!;
    private LineEdit _addressEdit = null!;
    private LineEdit _portEdit = null!;
    private Label _status = null!;
    private Label _lobby = null!;
    private Button _joinButton = null!;
    private NetworkManager _net = null!;
    private int _selectedSlot = 1;

    public override void _Ready()
    {
        // Ensure mouse is visible for UI interaction.
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _net = SceneManager.EnsureNetworkManager();

        // Load last player name from config.
        var cfg = new ConfigFile();
        if (cfg.Load("user://settings.cfg") == Error.Ok)
        {
            string savedName = cfg.GetValue("player", "name", "Kommandant").AsString();
            if (!string.IsNullOrWhiteSpace(savedName)) _net.PlayerName = savedName;
        }

        // Auto-join for automated testing: --autojoin <address> <port>
        var args = OS.GetCmdlineArgs();
        int idx = Array.IndexOf(args, "--autojoin");
        if (idx >= 0 && idx + 2 < args.Length)
        {
            _net.PlayerName = "AutoClient";
            string addr = args[idx + 1];
            if (int.TryParse(args[idx + 2], out int port) && _net.JoinGame(addr, port, _net.PlayerName))
            {
                _net.SessionStarted += () => SceneManager.Open(SceneManager.SpaceScene);
                return;
            }
        }

        _net.SessionEnded += () => { _joinButton.Disabled = false; UpdateLobby(); };
        _net.StatusChanged += s => { if (IsInstanceValid(_status)) _status.Text = s; };
        _net.Events.EventPublished += _ => { if (IsInstanceValid(this)) CallDeferred(nameof(UpdateLobby)); };

        var bg = new ColorRect
        {
            Color = new Color(0.02f, 0.04f, 0.08f),
            AnchorRight = 1f, AnchorBottom = 1f
        };
        AddChild(bg);

        // Responsive: center the panel and let it size to its content instead of fixed offsets.
        var center = new CenterContainer
        {
            AnchorRight = 1f, AnchorBottom = 1f,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both
        };
        AddChild(center);
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(520, 0)
        };
        center.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_bottom", 20);
        panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        vbox.AddChild(new Label { Text = "SPACE FRONTIER", HorizontalAlignment = HorizontalAlignment.Center });
        vbox.AddChild(new Label
        {
            Text = "Persistente Kooperation · Max. 10 Spieler · gemeinsame Station",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(0.55f, 0.8f, 0.95f)
        });
        vbox.AddChild(new HSeparator());

        _nameEdit = AddField(vbox, "Spielername", _net.PlayerName);
        _addressEdit = AddField(vbox, "Host-IP", "127.0.0.1");
        _portEdit = AddField(vbox, "UDP-Port", "7777");

        vbox.AddChild(new Label { Text = "Save-Slot (1-5):" });
        var slotBox = new HBoxContainer();
        for (int i = 1; i <= 5; i++)
        {
            var slotBtn = new Button { Text = i.ToString(), ToggleMode = true };
            int captured = i;
            slotBtn.Pressed += () => { _selectedSlot = captured; UpdateSlotButtons(slotBox); };
            slotBox.AddChild(slotBtn);
        }
        vbox.AddChild(slotBox);

        var newGameBtn = new Button { Text = "Neues Spiel (Save loeschen + Host)" };
        newGameBtn.Pressed += () => StartNewGame();
        vbox.AddChild(newGameBtn);

        var hostSolo = new Button { Text = "Einzelspieler starten (lokaler Host)" };
        hostSolo.Pressed += () => StartHost(true);
        vbox.AddChild(hostSolo);

        var hostMulti = new Button { Text = "Host erstellen (Multiplayer)" };
        hostMulti.Pressed += () => StartHost(false);
        vbox.AddChild(hostMulti);

        _joinButton = new Button { Text = "Spiel beitreten" };
        _joinButton.Pressed += Join;
        vbox.AddChild(_joinButton);

        vbox.AddChild(new HSeparator());
        _status = new Label { Text = _net.Status, AutowrapMode = TextServer.AutowrapMode.Word };
        vbox.AddChild(_status);
        _lobby = new Label { Text = "Lobby: leer", AutowrapMode = TextServer.AutowrapMode.Word };
        vbox.AddChild(_lobby);

        vbox.AddChild(new HSeparator());
        var mapEditorBtn = new Button { Text = "Map Editor (3D)" };
        mapEditorBtn.Pressed += () => SceneManager.Open("res://Scenes/Editors/MapEditor.tscn");
        vbox.AddChild(mapEditorBtn);
        var missionEditorBtn = new Button { Text = "Mission Editor" };
        missionEditorBtn.Pressed += () => SceneManager.Open("res://Scenes/Editors/MissionEditor.tscn");
        vbox.AddChild(missionEditorBtn);

        var quit = new Button { Text = "Beenden" };
        quit.Pressed += () => GetTree().Quit();
        vbox.AddChild(quit);
    }

    private static LineEdit AddField(VBoxContainer parent, string label, string placeholder)
    {
        parent.AddChild(new Label { Text = label });
        var edit = new LineEdit { PlaceholderText = placeholder, Text = placeholder };
        parent.AddChild(edit);
        return edit;
    }

    private int ParsePort()
    {
        if (!int.TryParse(_portEdit.Text, out int port) || port < 1024 || port > 65535)
        {
            _status.Text = "Ungültiger Port (1024–65535)";
            return 7777;
        }
        return port;
    }

    private void StartHost(bool solo)
    {
        _net.PlayerName = string.IsNullOrWhiteSpace(_nameEdit.Text) ? "Kommandant" : _nameEdit.Text.Trim();
        _net.Persistence.SetActiveSlot(_selectedSlot);
        if (_net.StartHost(ParsePort(), _net.PlayerName))
        {
            _joinButton.Disabled = true;
            SceneManager.Open(SceneManager.SpaceScene);
        }
    }

    private void StartNewGame()
    {
        _net.PlayerName = string.IsNullOrWhiteSpace(_nameEdit.Text) ? "Kommandant" : _nameEdit.Text.Trim();
        _net.Persistence.SetActiveSlot(_selectedSlot);
        if (_net.StartNewGame(ParsePort(), _net.PlayerName))
        {
            _joinButton.Disabled = true;
            SceneManager.Open(SceneManager.SpaceScene);
        }
    }

    private void Join()
    {
        _net.PlayerName = string.IsNullOrWhiteSpace(_nameEdit.Text) ? "Spieler" : _nameEdit.Text.Trim();
        _net.Persistence.SetActiveSlot(_selectedSlot);
        if (_net.JoinGame(_addressEdit.Text, ParsePort(), _net.PlayerName))
        {
            _joinButton.Disabled = true;
            _net.SessionStarted += OnClientSessionStarted;
        }
    }

    private void OnClientSessionStarted()
    {
        _net.SessionStarted -= OnClientSessionStarted;
        SceneManager.Open(SceneManager.SpaceScene);
    }

    public override void _ExitTree()
    {
        if (_net != null)
        {
            _net.SessionEnded -= () => { _joinButton.Disabled = false; UpdateLobby(); };
            _net.StatusChanged -= s => _status.Text = s;
            _net.Events.EventPublished -= _ => CallDeferred(nameof(UpdateLobby));
        }
        base._ExitTree();
    }

    private void UpdateSlotButtons(HBoxContainer box)
    {
        foreach (var child in box.GetChildren())
            if (child is Button btn)
                btn.ButtonPressed = int.TryParse(btn.Text, out int n) && n == _selectedSlot;
    }

    private void SavePlayerName(string name)
    {
        var cfg = new ConfigFile();
        cfg.SetValue("player", "name", name);
        cfg.Save("user://settings.cfg");
    }

    private void UpdateLobby()
    {
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        var list = _net.Players.Lobby;
        _lobby.Text = list.Count == 0
            ? "Lobby: keine Spieler"
            : $"Lobby ({list.Count}/10):\n" + string.Join("\n", list.Select(e => $"  • {e.Name} [{e.Role}]"));
    }
}

