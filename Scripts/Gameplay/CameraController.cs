using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;
using SpaceFrontier.Stations;

namespace SpaceFrontier.Gameplay;

public enum CameraMode { Follow, Cockpit, External, Free, Avatar, HqFront, HqProfile, HqPlan }

/// <summary>
/// Ship cameras (Follow, Cockpit, External, Free, Avatar) plus orthographic-style
/// HQ inspection views (front / profile / plan) for the 8,064.5 m shared station.
/// </summary>
public partial class CameraController : Camera3D
{
    public CameraMode Mode { get; private set; } = CameraMode.Follow;
    public EntityId? FollowShipId { get; set; }
    public EntityId? TargetShipId { get; set; }
    public SpaceFrontier.Core.EntityId? AvatarOwnerId { get; set; }
    public Godot.Vector3? AvatarPosition { get; set; }
    public Godot.Quaternion? AvatarOrientation { get; set; }
    public float AvatarPitchDegrees { get; set; }
    private CameraMode? _modeBeforeHqInspection;
    private float _freeYaw;
    private float _freePitch;
    // Exponential smoothing bridges 20 Hz fixed-tick updates to smooth 60+ FPS rendering.
    private Godot.Vector3 _smoothShipPos;
    private Godot.Quaternion _smoothShipRot = Godot.Quaternion.Identity;
    private bool _hasShipSmooth;

    private bool IsHqInspection => Mode is CameraMode.HqFront or CameraMode.HqProfile or CameraMode.HqPlan;

    public override void _Ready()
    {
        Fov = 72f;
        Near = 0.01f;
        // Far enough to see the full 8,064.5 m HQ from its approach and inspection views.
        Far = 30000f;
    }

    public void CycleMode()
    {
        if (IsHqInspection)
        {
            Mode = _modeBeforeHqInspection ?? CameraMode.Follow;
            _modeBeforeHqInspection = null;
            return;
        }
        Mode = (CameraMode)(((int)Mode + 1) % 5);
    }

    public void CycleModeTo(CameraMode mode) => Mode = mode;

    /// <summary>F4 cycles HQ front / profile / plan / back to ship camera.</summary>
    public void CycleHqInspection()
    {
        if (!IsHqInspection)
        {
            _modeBeforeHqInspection = Mode;
            Mode = CameraMode.HqFront;
            return;
        }
        Mode = Mode switch
        {
            CameraMode.HqFront => CameraMode.HqProfile,
            CameraMode.HqProfile => CameraMode.HqPlan,
            _ => _modeBeforeHqInspection ?? CameraMode.Follow
        };
        if (!IsHqInspection) _modeBeforeHqInspection = null;
    }

    public void UpdateCamera(ShipState? ship, ShipState? target, double delta)
    {
        if (IsHqInspection)
        {
            float midZ = -(StationHeadquarters.FrontSectionLength + StationHeadquarters.RotatingLength * 0.5f);
            switch (Mode)
            {
                case CameraMode.HqFront:
                    GlobalPosition = new Vector3(0f, 350f, 3400f);
                    LookAt(new Vector3(0f, 0f, -1800f), Vector3.Up);
                    break;
                case CameraMode.HqProfile:
                    GlobalPosition = new Vector3(6200f, 250f, midZ);
                    LookAt(new Vector3(0f, 0f, midZ), Vector3.Up);
                    break;
                case CameraMode.HqPlan:
                    GlobalPosition = new Vector3(0f, 7200f, midZ);
                    LookAt(new Vector3(0f, 0f, midZ), new Vector3(0f, 0f, -1f));
                    break;
            }
            return;
        }

        if (Mode == CameraMode.Free)
        {
            float speed = Input.IsActionPressed("ship_boost") ? 600f : 180f;
            var camForward = -GlobalTransform.Basis.Z;
            var right = GlobalTransform.Basis.X;
            Vector3 move = Vector3.Zero;
            if (Input.IsActionPressed("ship_thrust_forward")) move += camForward;
            if (Input.IsActionPressed("ship_thrust_back")) move -= camForward;
            if (Input.IsActionPressed("ship_strafe_right")) move += right;
            if (Input.IsActionPressed("ship_strafe_left")) move -= right;
            if (Input.IsActionPressed("ship_strafe_up")) move += Vector3.Up;
            if (Input.IsActionPressed("ship_strafe_down")) move -= Vector3.Up;
            Position += move.Normalized() * speed * (float)delta;

            if (Input.IsActionPressed("ship_yaw_left")) _freeYaw += 1.5f * (float)delta;
            if (Input.IsActionPressed("ship_yaw_right")) _freeYaw -= 1.5f * (float)delta;
            if (Input.IsActionPressed("ship_pitch_up")) _freePitch += 1.5f * (float)delta;
            if (Input.IsActionPressed("ship_pitch_down")) _freePitch -= 1.5f * (float)delta;
            RotationDegrees = new Vector3(Mathf.Clamp(_freePitch, -85f, 85f), _freeYaw, 0f);
            return;
        }

        if (ship is null) return;
        var q = new Quaternion(ship.Orientation.X, ship.Orientation.Y, ship.Orientation.Z, ship.Orientation.W);
        Vector3 pos = new(ship.Position.X, ship.Position.Y, ship.Position.Z);
        if (!_hasShipSmooth)
        {
            _smoothShipPos = pos;
            _smoothShipRot = q;
            _hasShipSmooth = true;
        }
        else
        {
            float blend = Mathf.Clamp((float)delta * 28f, 0f, 1f);
            _smoothShipPos = _smoothShipPos.Lerp(pos, blend);
            _smoothShipRot = _smoothShipRot.Slerp(q, blend);
        }
        var basis = new Basis(_smoothShipRot);
        pos = _smoothShipPos;
        Vector3 forward = -basis.Z;
        Vector3 up = basis.Y;

        if (Mode == CameraMode.Avatar && AvatarPosition is not null)
        {
            var avatarBasis = new Basis(AvatarOrientation ?? Godot.Quaternion.Identity);
            var avatarPos = AvatarPosition.Value;
            var avatarUp = avatarBasis.Y;
            // Third-person follow BEHIND the 1.80 m avatar, looking forward through the cockpit window.
            GlobalPosition = avatarPos + avatarBasis.Z * 1.35f + avatarUp * 1.65f;
            // Free look up/down: pitch shifts the look target vertically while keeping
            // the avatar centered when pitch is 0.
            float pitchRad = Mathf.DegToRad(Mathf.Clamp(AvatarPitchDegrees, -60f, 60f));
            var lookTarget = avatarPos + avatarUp * (1.30f + 4f * Mathf.Sin(pitchRad))
                             - avatarBasis.Z * (3f * (1f - Mathf.Cos(pitchRad)));
            LookAt(lookTarget, avatarUp);
            return;
        }
        switch (Mode)
        {
            case CameraMode.Cockpit:
                // Position camera inside the cockpit, behind the front instrument panel.
                GlobalPosition = pos + forward * 0.05f + up * 0.08f;
                GlobalTransform = new Transform3D(basis, GlobalPosition);
                break;
            case CameraMode.External:
                GlobalPosition = pos - forward * 11f + up * 4.5f;
                LookAt(pos + forward * 25f, up);
                break;
            default:
                Vector3 desired = pos - forward * 18f + up * 5f;
                GlobalPosition = GlobalPosition.Lerp(desired, Mathf.Clamp((float)delta * 7f, 0f, 1f));
                Vector3 lookTarget = target is not null
                    ? new Vector3(target.Position.X, target.Position.Y, target.Position.Z)
                    : pos + forward * 40f;
                LookAt(lookTarget, up);
                break;
        }
    }
}
