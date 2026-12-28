using Godot;
using Vec2 = Godot.Vector2;
using Vec3 = Godot.Vector3;
using SpaceFrontier.Core;
using SpaceFrontier.Networking;
using SpaceFrontier.Stations;
using SpaceFrontier.Factions;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Gameplay;

/// <summary>
/// Sektor-Karte: 2D-Overlay mit Sternensystemen, Spielerposition, NPC-Flotten,
/// Stationen, Sprungpunkten und Handelsrouten. Toggle mit 'K'.
/// </summary>
public partial class SectorMap : Control
{
    private readonly NetworkManager _net;
    private bool _visible;
    private float _zoom = 1f;
    private Vec2 _pan = Vector2.Zero;
    private string? _selectedSystem;

    public SectorMap(NetworkManager net)
    {
        _net = net;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    public void Toggle()
    {
        _visible = !_visible;
        Visible = _visible;
        if (_visible) QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_visible) QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_visible) return;

        var rect = GetRect();
        float cx = rect.Size.X / 2f + _pan.X;
        float cy = rect.Size.Y / 2f + _pan.Y;
        float scale = 0.08f * _zoom;

        // Background
        DrawRect(rect, new Color(0.02f, 0.03f, 0.08f, 0.92f));

        // Grid
        DrawGrid(cx, cy, scale);

        // Trade routes
        foreach (var route in UniverseData.Routes)
        {
            var from = UniverseData.Systems.FirstOrDefault(s => s.Id == route.FromSystem);
            var to = UniverseData.Systems.FirstOrDefault(s => s.Id == route.ToSystem);
            if (from == null || to == null) continue;
            var fromPos = WorldToScreen(from.Position, cx, cy, scale);
            var toPos = WorldToScreen(to.Position, cx, cy, scale);
            DrawLine(fromPos, toPos, new Color(0.3f, 0.6f, 0.4f, 0.5f), 1.5f);
        }

        // Star systems
        foreach (var sys in UniverseData.Systems)
        {
            var pos = WorldToScreen(sys.Position, cx, cy, scale);
            bool isSelected = sys.Id == _selectedSystem;
            float radius = isSelected ? 8f : 5f;
            DrawCircle(pos, radius, new Color(0.9f, 0.85f, 0.6f));
            DrawCircle(pos, radius - 2f, new Color(0.1f, 0.1f, 0.2f));
            DrawString(ThemeDB.FallbackFont, pos + new Vector2(8, 4), sys.Name,
                HorizontalAlignment.Left, -1, 12, new Color(0.8f, 0.9f, 1f));
        }

        // Player ships
        var local = GetLocalShip();
        if (local != null)
        {
            var pos = WorldToScreen3D(local.Position, cx, cy, scale);
            DrawCircle(pos, 4f, Colors.LimeGreen);
            DrawString(ThemeDB.FallbackFont, pos + new Vector2(6, -6), "Du",
                HorizontalAlignment.Left, -1, 11, Colors.LimeGreen);
        }

        // NPC fleets
        foreach (var fleet in _net.World.Fleets.Fleets.Values)
        {
            var pos = WorldToScreen3D(fleet.FormationCenter, cx, cy, scale);
            Color color = fleet.Order switch
            {
                FleetOrder.Attack => Colors.Red,
                FleetOrder.Retreat => Colors.Orange,
                FleetOrder.Patrol => Colors.Yellow,
                _ => Colors.Gray
            };
            DrawCircle(pos, 3f, color);
            DrawString(ThemeDB.FallbackFont, pos + new Vector2(5, -5), fleet.Name,
                HorizontalAlignment.Left, -1, 10, color);
        }

        // Station marker
        var stationPos = WorldToScreen3D(new System.Numerics.Vector3(_net.World.Station.Position.X, _net.World.Station.Position.Y, _net.World.Station.Position.Z), cx, cy, scale);
        DrawCircle(stationPos, 6f, new Color(0.3f, 0.7f, 1f));
        DrawString(ThemeDB.FallbackFont, stationPos + new Vector2(8, 4), "Station",
            HorizontalAlignment.Left, -1, 11, new Color(0.3f, 0.7f, 1f));

        // Legend
        DrawLegend(rect);
    }

    private void DrawGrid(float cx, float cy, float scale)
    {
        var gridColor = new Color(0.15f, 0.2f, 0.3f, 0.4f);
        int gridStep = 500;
        for (int x = -2000; x <= 2000; x += gridStep)
        {
            var p1 = new Vector2(cx + x * scale, cy - 2000 * scale);
            var p2 = new Vector2(cx + x * scale, cy + 2000 * scale);
            DrawLine(p1, p2, gridColor, 0.5f);
        }
        for (int y = -2000; y <= 2000; y += gridStep)
        {
            var p1 = new Vector2(cx - 2000 * scale, cy + y * scale);
            var p2 = new Vector2(cx + 2000 * scale, cy + y * scale);
            DrawLine(p1, p2, gridColor, 0.5f);
        }
    }

    private void DrawLegend(Rect2 rect)
    {
        float x = 16; float y = rect.Size.Y - 120;
        DrawString(ThemeDB.FallbackFont, new Vector2(x, y), "Legende:", HorizontalAlignment.Left, -1, 12, Colors.White);
        DrawCircle(new Vector2(x + 8, y + 16), 4f, new Color(0.9f, 0.85f, 0.6f)); DrawString(ThemeDB.FallbackFont, new Vector2(x + 18, y + 20), "Sternensystem", HorizontalAlignment.Left, -1, 11, Colors.White);
        DrawCircle(new Vector2(x + 8, y + 32), 4f, Colors.LimeGreen); DrawString(ThemeDB.FallbackFont, new Vector2(x + 18, y + 36), "Spieler", HorizontalAlignment.Left, -1, 11, Colors.White);
        DrawCircle(new Vector2(x + 8, y + 48), 4f, new Color(0.3f, 0.7f, 1f)); DrawString(ThemeDB.FallbackFont, new Vector2(x + 18, y + 52), "Station", HorizontalAlignment.Left, -1, 11, Colors.White);
        DrawCircle(new Vector2(x + 8, y + 64), 4f, Colors.Red); DrawString(ThemeDB.FallbackFont, new Vector2(x + 18, y + 68), "Feindliche Flotte", HorizontalAlignment.Left, -1, 11, Colors.White);
        DrawString(ThemeDB.FallbackFont, new Vector2(x, y + 85), "K: Karte | Mausrad: Zoom | WASD: Pan", HorizontalAlignment.Left, -1, 10, new Color(0.6f, 0.7f, 0.8f));
    }

    private Vec2 WorldToScreen(Vector3Like pos, float cx, float cy, float scale)
    {
        return new Vector2(cx + pos.X * scale, cy + pos.Z * scale);
    }

    private Vec2 WorldToScreen3D(System.Numerics.Vector3 pos, float cx, float cy, float scale)
    {
        return new Vec2(cx + pos.X * scale, cy + pos.Z * scale);
    }

    private ShipState? GetLocalShip()
    {
        if (!_net.LocalPlayerId.Value.Equals(Guid.Empty) &&
            _net.World.Players.TryGetValue(_net.LocalPlayerId, out var player) &&
            _net.World.Ships.TryGetValue(player.ActiveShipId, out var ship))
            return ship;
        return null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("sector_map"))
        {
            Toggle();
            GetViewport().SetInputAsHandled();
        }

        if (!_visible) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) { _zoom = Mathf.Min(4f, _zoom * 1.1f); QueueRedraw(); }
            if (mb.ButtonIndex == MouseButton.WheelDown) { _zoom = Mathf.Max(0.2f, _zoom * 0.9f); QueueRedraw(); }
        }

        if (@event is InputEventKey key && key.Pressed)
        {
            if (key.Keycode == Key.W) _pan.Y -= 20;
            if (key.Keycode == Key.S) _pan.Y += 20;
            if (key.Keycode == Key.A) _pan.X -= 20;
            if (key.Keycode == Key.D) _pan.X += 20;
            QueueRedraw();
        }
    }
}
