using Godot;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Gameplay;

public enum CameraMode { Follow, Cockpit, External, Free }

/// <summary>Four camera views: Follow, Cockpit, External and free-fly inspection.</summary>
public partial class CameraController : Camera3D
{
    public CameraMode Mode { get; private set; } = CameraMode.Follow;
    public EntityId? FollowShipId { get; set; }
    public EntityId? TargetShipId { get; set; }
    private float _freeYaw;
    private float _freePitch;

    public override void _Ready()
    {
        Fov = 72f;
        Near = 0.01f;
        Far = 6000f;
    }

    public void CycleMode() => Mode = (CameraMode)(((int)Mode + 1) % 4);

    public void UpdateCamera(ShipState? ship, ShipState? target, double delta)
    {
        if (Mode == CameraMode.Free)
        {
            float speed = Input.IsActionPressed("ship_boost") ? 180f : 45f;
            var camForward = -GlobalTransform.Basis.Z;
            var right = GlobalTransform.Basis.X;
            Vector3 move = Vector3.Zero;
            if (Input.IsActionPressed("ship_thrust_forward")) move += camForward;
            if (Input.IsActionPressed("ship_thrust_back")) move -= camForward;
            if (Input.IsActionPressed("ship_strafe_right")) move += right;
            if (Input.IsActionPressed("ship_strafe_left")) move -= right;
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
        var basis = new Basis(q);
        Vector3 pos = new(ship.Position.X, ship.Position.Y, ship.Position.Z);
        Vector3 forward = -basis.Z;
        Vector3 up = basis.Y;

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
