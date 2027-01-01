using Godot;
using SpaceFrontier.Audio;
using SpaceFrontier.Core;
using SpaceFrontier.Networking;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;
using Vec3 = System.Numerics.Vector3;

namespace SpaceFrontier.Gameplay;

/// <summary>Main 3D space scene: starfield, shared station, ships, projectiles, camera and HUD.</summary>
public partial class SpaceScene : Node3D
{
    private NetworkManager _net = null!;
    private StationView _stationView = null!;
    private Node3D _shipContainer = null!;
    private Node3D _projectileContainer = null!;
    private CameraController _camera = null!;
    private Hud _hud = null!;
    private SectorMap _sectorMap = null!;
    private readonly Dictionary<EntityId, ShipView> _shipViews = [];
    private readonly Dictionary<EntityId, MeshInstance3D> _projectileViews = [];
    private readonly HashSet<EntityId> _knownProjectiles = [];
    private readonly HashSet<EntityId> _knownExplosions = [];
    private readonly Dictionary<EntityId, (Vec3 Pos, System.Numerics.Quaternion Rot)> _hostSmooth = [];
    private EntityId? _targetId;
    private bool _mouseFlight;
    private float _mousePitch;
    private float _mouseYaw;
    private double _hudTimer;
    private long _lastDeltaTick;
    private long _ackedSeq;
    private ShipState? _predictedLocalShip;
    private PlayerAvatar? _avatarNode;
    private float _lastAvatarInput;
    private bool _pendingAvatarToggle;

    public override void _Ready()
    {
        _net = SceneManager.EnsureNetworkManager();
        if (!_net.InSession)
        {
            SceneManager.Open(SceneManager.MainMenu);
            return;
        }

        AddChild(new SpaceEnvironment { Name = "SpaceEnvironment" });
        AddChild(new Starfield { Name = "Starfield" });
        _stationView = new StationView { Name = "Station" };
        AddChild(_stationView);
        _shipContainer = new Node3D { Name = "Ships" };
        AddChild(_shipContainer);
        _projectileContainer = new Node3D { Name = "Projectiles" };
        AddChild(_projectileContainer);
        _camera = new CameraController { Name = "Camera" };
        AddChild(_camera);
        MakeCurrentCamera();
        _hud = new Hud(_net);
        AddChild(_hud);
        _sectorMap = new SectorMap(_net);
        AddChild(_sectorMap);

        _net.Registry.BindContainers(_shipContainer, _projectileContainer);
        _net.Events.EventPublished += OnWorldEvent;
        _hud.Refresh(GetLocalShip());
    }

    private void MakeCurrentCamera() => _camera.Current = true;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            // F4 cycles HQ front / profile / plan inspection views; F6 toggles orthographic reference planes.
            if (key.Keycode == Key.F4) { _camera.CycleHqInspection(); MakeCurrentCamera(); }
            if (key.Keycode == Key.F6) _stationView.ShowReferencePlanes = !_stationView.ShowReferencePlanes;
            if (key.Keycode == Key.F7)
            {
                _mouseFlight = false;
                Input.MouseMode = Input.MouseModeEnum.Visible;
                _hud.ToggleHqZoneMenu();
            }
            if (key.Keycode == Key.F9)
            {
                _mouseFlight = false;
                Input.MouseMode = Input.MouseModeEnum.Visible;
                _hud.ToggleOverviewPanel();
            }
            if (key.Keycode == Key.F10 && _stationView.Headquarters is not null)
            {
                var hq = _stationView.Headquarters;
                hq.AutoRotate = !hq.AutoRotate;
                _hud.ShowBanner(hq.AutoRotate
                    ? $"Rotationsschwerkraft AN ({hq.GravityRpm:0.00} RPM)"
                    : "Rotationsschwerkraft AUS");
            }
        }
        if (@event.IsActionPressed("camera_next")) _camera.CycleMode();
        if (@event.IsActionPressed("ship_target_next")) CycleTarget();
        if (@event.IsActionPressed("toggle_mouse_flight"))
        {
            _mouseFlight = !_mouseFlight;
            Input.MouseMode = _mouseFlight ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        }
        if (_mouseFlight && @event is InputEventMouseMotion motion)
        {
            _mouseYaw += motion.Relative.X * 0.003f;
            _mousePitch -= motion.Relative.Y * 0.003f;
            _mousePitch = Mathf.Clamp(_mousePitch, -1.2f, 1.2f);
        }
        if (@event.IsActionPressed("toggle_avatar"))
        {
            _pendingAvatarToggle = true;
            if (_camera.Mode != CameraMode.Avatar)
            {
                _camera.CycleModeTo(CameraMode.Avatar);
                // Free mouse look for the avatar.
                _mouseFlight = true;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else
            {
                _camera.CycleModeTo(CameraMode.Cockpit);
                _mouseFlight = false;
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }
        }
        if (@event.IsActionPressed("toggle_build")) _hud.ToggleBuildPanel();
        if (@event.IsActionPressed("toggle_console")) _hud.ToggleConsole();
        if (@event.IsActionPressed("ui_cancel"))
        {
            _mouseFlight = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            _net.StopSession();
            SceneManager.Open(SceneManager.MainMenu);
        }
    }

    public override void _Process(double delta)
    {
        var local = GetLocalShip();
        SubmitFlightInput(local);

        // Client prediction: reconcile when new delta arrives, then predict.
        if (_net.IsClient && local is not null)
        {
            var netDelta = _net.Replication.LastDelta;
            if (netDelta is not null && netDelta.Tick > _lastDeltaTick)
            {
                _lastDeltaTick = netDelta.Tick;
                _ackedSeq = _net.Replication.LocalSequence;
            }
            _predictedLocalShip = _net.Replication.Predictor.Predict(local, _ackedSeq, SimulationWorld.FixedTickSeconds);
        }
        else
        {
            _predictedLocalShip = null;
        }

        SyncShipVisuals(local, delta);
        SyncProjectiles();
        SyncExplosions();
        _stationView.Sync(_net.World.Station, delta);
        _camera.FollowShipId = local?.Id;
        _camera.TargetShipId = _targetId;
        var localAvatar = GetLocalAvatar();
        if (localAvatar is not null)
        {
            _camera.AvatarPosition = new Godot.Vector3(localAvatar.Position.X, localAvatar.Position.Y, localAvatar.Position.Z);
            _camera.AvatarOrientation = new Godot.Quaternion(localAvatar.Orientation.X, localAvatar.Orientation.Y,
                localAvatar.Orientation.Z, localAvatar.Orientation.W);
            _camera.AvatarPitchDegrees = localAvatar.Pitch;
        }
        _camera.UpdateCamera(local, FindTarget(), delta);
        if (local is not null && _shipViews.TryGetValue(local.Id, out var localView))
            localView.SetCockpitMode(_camera.Mode == CameraMode.Cockpit || localAvatar is not null);
        SyncAvatar(local);

        _hudTimer += delta;
        if (_hudTimer >= 0.1)
        {
            _hudTimer = 0;
            _hud.Refresh(local);
            _hud.QueueRedraw();
        }
    }

    private void SubmitFlightInput(ShipState? local)
    {
        if (local is null) return;
        // Consume toggle once; only ONE command per frame (ConsumeCommands keeps last per player).
        bool toggleAvatar = _pendingAvatarToggle;
        _pendingAvatarToggle = false;

        // Don't process movement input when interacting with UI elements, but still send toggle.
        if (GetViewport()?.GuiGetHoveredControl() != null)
        {
            if (toggleAvatar)
            {
                var uiCmd = _net.Replication.CreateLocalCommand(0f, Vec3.Zero, Vec3.Zero, false, false, _targetId);
                uiCmd.ToggleAvatar = true;
                uiCmd.AvatarControl = GetLocalAvatar() is not null;
                _net.Replication.SubmitLocalCommand(uiCmd);
            }
            return;
        }
        float thrust = (Input.IsActionPressed("ship_thrust_forward") ? 1f : 0f)
                     - (Input.IsActionPressed("ship_thrust_back") ? 1f : 0f);
        Vec3 strafe = new(
            (Input.IsActionPressed("ship_strafe_right") ? 1f : 0f) - (Input.IsActionPressed("ship_strafe_left") ? 1f : 0f),
            (Input.IsActionPressed("ship_strafe_up") ? 1f : 0f) - (Input.IsActionPressed("ship_strafe_down") ? 1f : 0f),
            0f);
        // Combine mouse and keyboard rotation (both work simultaneously).
        float mousePitch = _mouseFlight ? Mathf.Clamp(_mousePitch, -1f, 1f) : 0f;
        float mouseYaw = _mouseFlight ? Mathf.Clamp(_mouseYaw, -1f, 1f) : 0f;
        // Positive Rotation.X = look/pitch up (both mouse and keyboard).
        float kbPitch = (Input.IsActionPressed("ship_pitch_up") ? 1f : 0f) - (Input.IsActionPressed("ship_pitch_down") ? 1f : 0f);
        // Positive Rotation.Y = turn right (both mouse and keyboard).
        float kbYaw = (Input.IsActionPressed("ship_yaw_right") ? 1f : 0f) - (Input.IsActionPressed("ship_yaw_left") ? 1f : 0f);
        float kbRoll = (Input.IsActionPressed("ship_roll_right") ? 1f : 0f) - (Input.IsActionPressed("ship_roll_left") ? 1f : 0f);

        Vec3 rotation = new(
            Mathf.Clamp(mousePitch + kbPitch, -1f, 1f),
            Mathf.Clamp(mouseYaw + kbYaw, -1f, 1f),
            kbRoll);

        // Decay mouse accumulators for ship flight; avatar uses continuous free look.
        if (_mouseFlight && _camera.Mode != CameraMode.Avatar)
        {
            _mousePitch *= 0.85f;
            _mouseYaw *= 0.85f;
        }
        bool boost = Input.IsActionPressed("ship_boost");
        bool fire = Input.IsActionPressed("ship_fire") && GetViewport()?.GuiGetHoveredControl() == null;

        bool avatarControl = GetLocalAvatar() is not null;
        var cmd = _net.Replication.CreateLocalCommand(thrust, strafe, rotation, boost, fire, _targetId);
        cmd.AvatarControl = avatarControl;
        cmd.ToggleAvatar = toggleAvatar;
        _lastAvatarInput = avatarControl
            ? Mathf.Clamp(Mathf.Abs(thrust) + Mathf.Abs(strafe.X), 0f, 1f) : 0f;
        _net.Replication.SubmitLocalCommand(cmd);
    }

    private AvatarState? GetLocalAvatar()
    {
        if (_net.IsHost && _net.World.Players.TryGetValue(_net.LocalPlayerId, out var p) && p.AvatarActive && p.HasAvatar)
            return new AvatarState(p.Id, p.AvatarPosition, p.AvatarOrientation, p.AvatarActive, p.HasAvatar, p.AvatarPitch);
        if (_net.ReplicatedAvatars.TryGetValue(_net.LocalPlayerId, out var a) && a.Active)
            return a;
        return null;
    }

    private void SyncAvatar(ShipState? ship)
    {
        var avatar = GetLocalAvatar();
        if (avatar is null || !avatar.Active || ship is null)
        {
            if (_avatarNode != null) _avatarNode.Visible = false;
            return;
        }
        if (_avatarNode is null)
        {
            var scene = ResourceLoader.Load<PackedScene>("res://Scenes/Player/PlayerAvatar.tscn");
            if (scene is null) return;
            _avatarNode = scene.Instantiate<PlayerAvatar>();
            AddChild(_avatarNode);
        }
        _avatarNode.Visible = true;
        _avatarNode.Position = new Godot.Vector3(avatar.Position.X, avatar.Position.Y, avatar.Position.Z);
        _avatarNode.Quaternion = new Godot.Quaternion(avatar.Orientation.X, avatar.Orientation.Y,
            avatar.Orientation.Z, avatar.Orientation.W);
        _avatarNode.SetMovement(_lastAvatarInput);
    }

    private ShipState? GetLocalShip()
    {
        if (!_net.LocalPlayerId.Value.Equals(Guid.Empty) &&
            _net.World.Players.TryGetValue(_net.LocalPlayerId, out var player) &&
            _net.World.Ships.TryGetValue(player.ActiveShipId, out var authoritative))
            return authoritative;

        var delta = _net.Replication.LastDelta;
        if (delta is null) return null;
        var target = _net.World.Players.GetValueOrDefault(_net.LocalPlayerId)?.ActiveShipId;
        return delta.ChangedShips.FirstOrDefault(s => target.HasValue && s.Id == target.Value)
            ?? delta.ChangedShips.FirstOrDefault(s => s.OwnerId == _net.LocalPlayerId);
    }

    private ShipState? FindTarget() =>
        _targetId.HasValue ? _net.World.Ships.GetValueOrDefault(_targetId.Value) : null;

    private void CycleTarget()
    {
        var candidates = _net.World.Ships.Values.Where(s => s.Alive && s.Id != GetLocalShip()?.Id).ToArray();
        if (candidates.Length == 0) { _targetId = null; return; }
        int index = Array.FindIndex(candidates, s => s.Id == _targetId);
        _targetId = candidates[(index + 1) % candidates.Length].Id;
    }

    private void SyncShipVisuals(ShipState? local, double delta)
    {
        var visibleShips = _net.IsHost
            ? _net.World.Ships.Values.ToList()
            : _net.Replication.LastDelta?.ChangedShips ?? [];

        foreach (var ship in visibleShips)
        {
            if (!_shipViews.TryGetValue(ship.Id, out var view))
            {
                view = ShipView.Create(ship);
                _shipViews[ship.Id] = view;
                _shipContainer.AddChild(view);
                _net.Registry.Register(ship.Id, view);
            }
            view.UpdateVisual(ship);
            if (_net.IsClient && ship.Id != local?.Id && _net.Replication.Interpolators.TryGetValue(ship.Id, out var interp))
            {
                var (pos, rot) = interp.Evaluate(Time.GetUnixTimeFromSystem() - 0.1);
                _net.Registry.ApplyTransform(ship.Id, pos, rot);
            }
            else if (_net.IsHost)
            {
                ApplyHostSmoothed(ship, delta);
            }
            else if (ship.Id != local?.Id)
            {
                _net.Registry.ApplyTransform(ship.Id, ship.Position, ship.Orientation);
            }
        }

        if (local is not null)
        {
            if (!_shipViews.TryGetValue(local.Id, out var localView))
            {
                localView = ShipView.Create(local);
                _shipViews[local.Id] = localView;
                _shipContainer.AddChild(localView);
                _net.Registry.Register(local.Id, localView);
            }
            localView.UpdateVisual(local);
            if (_net.IsClient)
            {
                var display = _predictedLocalShip ?? local;
                var (smoothPos, smoothRot) = _net.Replication.Predictor.SmoothDisplay(
                    display.Position, display.Orientation, 15f, (float)delta);
                _net.Registry.ApplyTransform(local.Id, smoothPos, smoothRot);
            }
            else
            {
                ApplyHostSmoothed(local, delta);
            }
        }

        foreach (var (id, view) in _shipViews.ToArray())
            if (visibleShips.All(s => s.Id != id) && (local is null || local.Id != id))
            {
                view.QueueFree();
                _shipViews.Remove(id);
                _net.Registry.Remove(id);
            }
    }

    private void ApplyHostSmoothed(ShipState ship, double delta)
    {
        float blend = Mathf.Clamp((float)delta * 28f, 0f, 1f);
        if (!_hostSmooth.TryGetValue(ship.Id, out var s))
            s = (ship.Position, ship.Orientation);
        else
        {
            s.Pos = Vec3.Lerp(s.Pos, ship.Position, blend);
            s.Rot = System.Numerics.Quaternion.Slerp(s.Rot, ship.Orientation, blend);
        }
        _hostSmooth[ship.Id] = s;
        _net.Registry.ApplyTransform(ship.Id, s.Pos, s.Rot);
    }

    private void SyncProjectiles()
    {
        var projectiles = _net.IsHost
            ? _net.World.Combat.Projectiles.ToList()
            : _net.Replication.LastDelta?.Projectiles ?? [];

        foreach (var p in projectiles)
        {
            if (!_knownProjectiles.Contains(p.Id))
            {
                _knownProjectiles.Add(p.Id);
                PlaySound(p.WeaponType switch
                {
                    Combat.WeaponType.Plasma => AudioFX.Plasma(),
                    Combat.WeaponType.Missile or Combat.WeaponType.Torpedo => AudioFX.Rocket(),
                    _ => AudioFX.Laser()
                }, new Vector3(p.Position.X, p.Position.Y, p.Position.Z));
            }
            if (!_projectileViews.TryGetValue(p.Id, out var mesh))
            {
                mesh = new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = Mathf.Max(0.25f, p.Radius), Height = Mathf.Max(0.5f, p.Radius * 2f) },
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = p.WeaponType is Combat.WeaponType.Plasma or Combat.WeaponType.Torpedo ? Colors.OrangeRed : Colors.Cyan,
                        EmissionEnabled = true,
                        Emission = p.WeaponType is Combat.WeaponType.Plasma or Combat.WeaponType.Torpedo ? Colors.OrangeRed * 2f : Colors.Cyan * 2f,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                    }
                };
                _projectileViews[p.Id] = mesh;
                _projectileContainer.AddChild(mesh);
            }
            mesh.Position = new Godot.Vector3(p.Position.X, p.Position.Y, p.Position.Z);
        }
        foreach (var (id, mesh) in _projectileViews.ToArray())
            if (projectiles.All(p => p.Id != id)) { mesh.QueueFree(); _projectileViews.Remove(id); _knownProjectiles.Remove(id); }

        // Track removed projectiles (cleanup known set).
        foreach (var id in _knownProjectiles.ToArray())
            if (projectiles.All(p => p.Id != id)) _knownProjectiles.Remove(id);
    }

    private void SyncExplosions()
    {
        var explosions = _net.IsHost
            ? _net.World.Combat.Explosions.ToList()
            : []; // clients receive explosions via events; play sound on ShipDestroyed event instead

        foreach (var ex in explosions)
        {
            if (_knownExplosions.Contains(ex.Id)) continue;
            _knownExplosions.Add(ex.Id);
            PlaySound(AudioFX.Explosion(), new Vector3(ex.Position.X, ex.Position.Y, ex.Position.Z));
        }
        foreach (var id in _knownExplosions.ToArray())
            if (explosions.All(e => e.Id != id)) _knownExplosions.Remove(id);
    }

    private void PlaySound(AudioStream stream, Vector3 position)
    {
        var player = new AudioStreamPlayer3D
        {
            Stream = stream,
            Position = position,
            VolumeDb = -6f,
            MaxDistance = 2000f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
        };
        AddChild(player);
        player.Play();
        player.Finished += () => player.QueueFree();
    }

    public override void _ExitTree()
    {
        _mouseFlight = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (_net != null && _net.Events != null)
            _net.Events.EventPublished -= OnWorldEvent;
        base._ExitTree();
    }

    private void OnWorldEvent(string message)
    {
        if (message.StartsWith("AutoLanding:"))
            _hud.ShowBanner("Automatische Landung");
        if (message.StartsWith("HqUndock:"))
            _hud.ShowBanner("Ablegen · Steuerung uebernommen");
        if (message.StartsWith("ShipDestroyed:") && _targetId is not null && message.Contains(_targetId.Value.ToString()))
            _targetId = null;
    }
}


