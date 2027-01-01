using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Networking;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Gameplay;

/// <summary>Cockpit HUD, radar, station build panel, lobby and resource overview.</summary>
public partial class Hud : Control
{
    private readonly NetworkManager _net;
    private Label _status = null!;
    private Label _shipInfo = null!;
    private Label _resources = null!;
    private Label _lobby = null!;
    private Label _messages = null!;
    private readonly List<string> _log = [];
    private PanelContainer? _buildPanel;
    private bool _buildVisible;
    private PanelContainer? _consolePanel;
    private PanelContainer? _zonePanel;
    private PanelContainer? _overviewPanel;
    private OptionButton? _builtDrop;
    private OptionButton? _unlockDrop;
    private RichTextLabel? _overviewDetails;
    private bool _consoleVisible;
    private readonly List<string> _consoleLog = [];
    private RichTextLabel? _consoleLabel;
    private Label? _banner;
    private double _bannerTimeLeft;

    public Hud(NetworkManager net)
    {
        _net = net;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Ready()
    {
        var top = new VBoxContainer();
        top.AddThemeConstantOverride("separation", 4);
        top.SetAnchorsPreset(LayoutPreset.TopWide);
        top.OffsetLeft = 16; top.OffsetTop = 12; top.OffsetRight = -16;
        AddChild(top);
        _status = new Label { Text = "SPACE FRONTIER" };
        _shipInfo = new Label { Text = "Schiff: –" };
        _resources = new Label { Text = "Ressourcen: –" };
        top.AddChild(_status);
        top.AddChild(_shipInfo);
        top.AddChild(_resources);

        var right = new PanelContainer();
        right.SetAnchorsPreset(LayoutPreset.TopRight);
        right.OffsetLeft = -310; right.OffsetTop = 90; right.OffsetRight = -12; right.OffsetBottom = 300;
        var rightBox = new VBoxContainer();
        right.AddChild(rightBox);
        _lobby = new Label { Text = "Besatzung (1/10)" };
        rightBox.AddChild(_lobby);
        var buildBtn = new Button { Text = "Stationsbau [B]" };
        buildBtn.Pressed += ToggleBuildPanel;
        rightBox.AddChild(buildBtn);
        var overviewBtn = new Button { Text = "Module & Freischaltungen [F9]" };
        overviewBtn.Pressed += ToggleOverviewPanel;
        rightBox.AddChild(overviewBtn);
        var leaveBtn = new Button { Text = "Sitzung verlassen" };
        leaveBtn.Pressed += () =>
        {
            _net.StopSession();
            SceneManager.Open(SceneManager.MainMenu);
        };
        rightBox.AddChild(leaveBtn);
        AddChild(right);

        _messages = new Label { AutowrapMode = TextServer.AutowrapMode.Word };
        _messages.SetAnchorsPreset(LayoutPreset.BottomWide);
        _messages.OffsetLeft = 16; _messages.OffsetTop = -140; _messages.OffsetRight = -16; _messages.OffsetBottom = -12;
        AddChild(_messages);

        _net.Events.EventPublished += PushMessage;
        _buildPanel = BuildStationPanel();
        AddChild(_buildPanel);
        _consolePanel = BuildConsolePanel();
        AddChild(_consolePanel);

        _banner = new Label
        {
            Text = "",
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(0.4f, 0.95f, 1f)
        };
        _banner.SetAnchorsPreset(LayoutPreset.CenterTop);
        _banner.OffsetTop = 110;
        AddChild(_banner);
    }

    public void PushMessage(string message)
    {
        _log.Add(message);
        if (_log.Count > 6) _log.RemoveAt(0);
        if (IsInsideTree()) _messages.Text = string.Join("\n", _log);
        _consoleLog.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
        if (_consoleLog.Count > 100) _consoleLog.RemoveAt(0);
        if (IsInsideTree() && _consoleLabel != null) _consoleLabel.Text = string.Join("\n", _consoleLog);
    }

    public void ToggleConsole()
    {
        _consoleVisible = !_consoleVisible;
        if (_consolePanel != null) _consolePanel.Visible = _consoleVisible;
    }

    public override void _Process(double delta)
    {
        if (_bannerTimeLeft > 0)
        {
            _bannerTimeLeft -= delta;
            if (_bannerTimeLeft <= 0 && _banner != null) _banner.Visible = false;
        }
    }

    public void ShowBanner(string text, double seconds = 3.5)
    {
        if (_banner == null) return;
        _banner.Text = text;
        _banner.Visible = true;
        _bannerTimeLeft = seconds;
    }

    public void ToggleOverviewPanel()
    {
        if (_overviewPanel == null)
        {
            _overviewPanel = BuildOverviewPanel();
            AddChild(_overviewPanel);
        }
        bool next = !_overviewPanel.Visible;
        _overviewPanel.Visible = next;
        if (next) RefreshOverview();
    }

    private PanelContainer BuildOverviewPanel()
    {
        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.CenterLeft);
        panel.OffsetLeft = 20; panel.OffsetTop = -230; panel.OffsetRight = 420; panel.OffsetBottom = 230;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(new Label { Text = "Station · Gebaut & Freischaltungen" });

        box.AddChild(new Label { Text = "Was wurde gebaut:" });
        _builtDrop = new OptionButton();
        _builtDrop.ItemSelected += idx => ShowOverviewDetails(_builtDrop.GetItemMetadata((int)idx).AsUInt64());
        box.AddChild(_builtDrop);

        box.AddChild(new Label { Text = "Was schaltet es frei:" });
        _unlockDrop = new OptionButton();
        _unlockDrop.ItemSelected += idx => ShowOverviewDetails(_unlockDrop.GetItemMetadata((int)idx).AsUInt64());
        box.AddChild(_unlockDrop);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(370, 260) };
        _overviewDetails = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = true };
        scroll.AddChild(_overviewDetails);
        box.AddChild(scroll);

        var close = new Button { Text = "Schliessen" };
        close.Pressed += () => _overviewPanel!.Visible = false;
        box.AddChild(close);
        panel.AddChild(box);
        return panel;
    }

    private void RefreshOverview()
    {
        if (_builtDrop == null || _unlockDrop == null || _overviewDetails == null) return;
        _builtDrop.Clear();
        _unlockDrop.Clear();

        var counts = new Dictionary<ModuleType, (int Count, int MaxLevel)>();
        foreach (var m in _net.World.Station.Modules)
        {
            counts.TryGetValue(m.Type, out var cur);
            counts[m.Type] = (cur.Count + 1, Math.Max(cur.MaxLevel, m.Level));
        }
        foreach (var (type, info) in counts)
        {
            string name = StationModules.Catalog[type].DisplayName;
            _builtDrop.AddItem($"{name} ×{info.Count} (Stufe {info.MaxLevel})");
            _builtDrop.SetItemMetadata(_builtDrop.ItemCount - 1, (ulong)type);
        }
        if (counts.Count == 0)
            _builtDrop.AddItem("Noch keine Module gebaut");

        foreach (ModuleType type in Enum.GetValues<ModuleType>())
        {
            bool built = counts.ContainsKey(type);
            _unlockDrop.AddItem($"{(built ? "[x] " : "[ ] ")}{StationModules.Catalog[type].DisplayName} → {StationModuleInfo.Unlocks(type)}");
            _unlockDrop.SetItemMetadata(_unlockDrop.ItemCount - 1, (ulong)type);
        }
        ShowOverviewDetails((ulong)ModuleType.CommandCenter);
    }

    private void ShowOverviewDetails(ulong typeValue)
    {
        if (_overviewDetails == null) return;
        var type = (ModuleType)typeValue;
        if (!StationModules.Catalog.ContainsKey(type)) return;
        _overviewDetails.Text = StationModuleInfo.Details(type);
    }

    public void ToggleHqZoneMenu()
    {
        if (_zonePanel == null)
        {
            _zonePanel = BuildZonePanel();
            AddChild(_zonePanel);
        }
        _zonePanel.Visible = !_zonePanel.Visible;
    }

    private PanelContainer BuildZonePanel()
    {
        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.OffsetLeft = -210; panel.OffsetTop = -160; panel.OffsetRight = 210; panel.OffsetBottom = 160;
        var box = new VBoxContainer();
        box.AddChild(new Label { Text = "HQ-Teleporter · Zone waehlen" });
        foreach (var zone in SpaceFrontier.Stations.HqZones.All)
        {
            var button = new Button { Text = SpaceFrontier.Stations.HqZones.Title(zone) + " teleportieren" };
            var captured = zone;
            button.Pressed += () => SubmitTeleport(captured);
            box.AddChild(button);
        }
        var undock = new Button { Text = "Ablegen / Starten" };
        undock.Pressed += () =>
        {
            var action = new ClientAction("UndockHq", "", Guid.NewGuid().ToString("N"));
            if (_net.IsHost) _net.ExecuteAuthoritativeAction(_net.LocalPlayerId, action);
            else _net.Lobby.SubmitAction(action);
            if (_zonePanel != null) _zonePanel.Visible = false;
        };
        box.AddChild(undock);
        var close = new Button { Text = "Schliessen" };
        close.Pressed += () => _zonePanel!.Visible = false;
        box.AddChild(close);
        panel.AddChild(box);
        return panel;
    }

    private void SubmitTeleport(SpaceFrontier.Stations.HqZone zone)
    {
        var action = new ClientAction("TeleportHqZone", zone.ToString(), Guid.NewGuid().ToString("N"));
        if (_net.IsHost) _net.ExecuteAuthoritativeAction(_net.LocalPlayerId, action);
        else _net.Lobby.SubmitAction(action);
        if (_zonePanel != null) _zonePanel.Visible = false;
    }

    public void ToggleBuildPanel()
    {
        _buildVisible = !_buildVisible;
        if (_buildPanel is not null) _buildPanel.Visible = _buildVisible;
    }

    public void Refresh(ShipState? ship)
    {
        if (!IsInsideTree()) return;
        var world = _net.World;
        _status.Text = $"{_net.Status}  |  Host: {_net.IsHost}  |  Tick: {world.Tick}  |  Kamera: [Tab]  |  Ziel: [T]";
        if (ship is not null)
        {
            var def = ship.GetDefinition();
            _shipInfo.Text = $"{ship.Name} · {ShipClassNames.German(def.Class)} | Hülle {ship.Hull:F0}/{def.HullMax:F0} | Schild {ship.Shield:F0}/{def.ShieldMax:F0} | Energie {ship.Energy:F0} | Tempo {ship.Velocity.Length():F1} m/s";
        }
        var r = world.Resources;
        _resources.Text = $"Gemeinsame Ressourcen: Legierung {r.Alloy} · Kristall {r.Crystal} · Treibstoff {r.Fuel} · Zellen {r.EnergyCells} · Forschung {r.ResearchData} | Energie {world.Station.PowerUsed:F0}/{world.Station.PowerCapacity:F0}";
        _lobby.Text = $"Besatzung ({world.Players.Count}/{SimulationWorld.MaxPlayers}):\n" +
            string.Join("\n", world.Players.Values.Select(p => $"  • {p.Name} [{(int)p.Role}]"));
    }

    private PanelContainer BuildConsolePanel()
    {
        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.FullRect);
        panel.OffsetLeft = 20; panel.OffsetTop = 60; panel.OffsetRight = -20; panel.OffsetBottom = -20;
        panel.Visible = false;
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _consoleLabel = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = true };
        _consoleLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        scroll.AddChild(_consoleLabel);
        panel.AddChild(scroll);
        _consoleLog.Add("[Console] F3 = Console ein/aus");
        _consoleLog.Add("[Console] B = Stationsbau | K = Sektor-Karte");
        _consoleLog.Add("[Console] Tab = Kamera | T = Ziel | M = Mouse-Flight | F7 = HQ-Teleporter | F9 = Module/Freischaltungen");
        _consoleLabel.Text = string.Join("\n", _consoleLog);
        return panel;
    }

    private PanelContainer BuildStationPanel()
    {
        var panel = new PanelContainer { Visible = false };
        panel.SetAnchorsPreset(LayoutPreset.Center);
        panel.OffsetLeft = -190; panel.OffsetTop = -220; panel.OffsetRight = 190; panel.OffsetBottom = 220;
        var box = new VBoxContainer();
        box.AddChild(new Label { Text = "Gemeinsame Station – Modulbau" });
        foreach (ModuleType type in Enum.GetValues<ModuleType>())
        {
            var def = StationModules.Catalog[type];
            var button = new Button { Text = $"{def.DisplayName} ({def.BuildCost.Alloy} Leg., {def.BuildCost.Crystal} Krist.)" };
            var captured = type;
            button.Pressed += () => SubmitBuild(captured);
            box.AddChild(button);
        }
        var close = new Button { Text = "Schließen" };
        close.Pressed += ToggleBuildPanel;
        box.AddChild(close);
        panel.AddChild(box);
        return panel;
    }

    private void SubmitBuild(ModuleType type)
    {
        var action = new ClientAction("BuildModule", type.ToString(), Guid.NewGuid().ToString("N"));
        if (_net.IsHost) _net.ExecuteAuthoritativeAction(_net.LocalPlayerId, action);
        else _net.Lobby.SubmitAction(action);
    }

    public override void _Draw()
    {
        // Radar scope in bottom-right corner.
        Vector2 center = new(Size.X - 110f, Size.Y - 110f);
        DrawCircle(center, 84f, new Color(0.05f, 0.15f, 0.2f, 0.55f));
        DrawArc(center, 84f, 0f, Mathf.Tau, 48, new Color(0.25f, 0.8f, 0.95f, 0.8f), 1.5f);
        DrawLine(center - Vector2.Right * 84f, center + Vector2.Right * 84f, new Color(0.2f, 0.6f, 0.75f, 0.35f), 1f);
        DrawLine(center - Vector2.Down * 84f, center + Vector2.Down * 84f, new Color(0.2f, 0.6f, 0.75f, 0.35f), 1f);

        var local = _net.World.Ships.GetValueOrDefault(_net.World.Players.GetValueOrDefault(_net.LocalPlayerId)?.ActiveShipId ?? default);
        if (local is null) return;
        foreach (var ship in _net.World.Ships.Values.Where(s => s.Id != local.Id))
        {
            Vector2 offset = new((ship.Position.X - local.Position.X) * 0.06f, (ship.Position.Z - local.Position.Z) * 0.06f);
            if (offset.Length() > 80f) offset = offset.Normalized() * 80f;
            DrawCircle(center + offset, 3.5f, ship.FactionId == "player_shared" ? Colors.Cyan : Colors.IndianRed);
        }
        DrawCircle(center, 4f, Colors.LimeGreen);
    }
}
