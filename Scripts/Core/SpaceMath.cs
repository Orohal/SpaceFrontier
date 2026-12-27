using System.Numerics;

namespace SpaceFrontier.Core;

/// <summary>
/// Pure-C# math helpers for 6-DOF flight, interpolation and network smoothing.
/// Godot uses -Z forward, +Y up, +X right (right-handed, same convention as System.Numerics).
/// </summary>
public static class SpaceMath
{
    public static readonly Vector3 Forward = new(0f, 0f, -1f);
    public static readonly Vector3 Right = new(1f, 0f, 0f);
    public static readonly Vector3 Up = new(0f, 1f, 0f);

    public static float Clamp(float value, float min, float max) =>
        value < min ? min : value > max ? max : value;

    public static Vector3 ClampComponents(Vector3 v, float min, float max) =>
        new(Clamp(v.X, min, max), Clamp(v.Y, min, max), Clamp(v.Z, min, max));

    public static Vector3 Rotate(Vector3 v, Quaternion q) =>
        Vector3.Transform(v, q);

    public static Vector3 RotateInverse(Vector3 v, Quaternion q) =>
        Vector3.Transform(v, Quaternion.Inverse(q));

    public static Quaternion FromEulerDegrees(float pitch, float yaw, float roll)
    {
        // Yaw around +Y, pitch around +X, roll around -Z (Godot convention).
        var qy = Quaternion.CreateFromAxisAngle(Up, MathF.PI / 180f * yaw);
        var qx = Quaternion.CreateFromAxisAngle(Right, MathF.PI / 180f * pitch);
        var qz = Quaternion.CreateFromAxisAngle(new Vector3(0f, 0f, -1f), MathF.PI / 180f * roll);
        return Quaternion.Normalize(qy * qx * qz);
    }

    public static Quaternion IntegrateAngularVelocity(Quaternion orientation, Vector3 angularVelocity, float dt)
    {
        float angle = angularVelocity.Length() * dt;
        if (angle <= 1e-7f) return Quaternion.Normalize(orientation);
        Vector3 axis = angularVelocity / angularVelocity.Length();
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, angle) * orientation);
    }

    public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
    {
        float dot = Quaternion.Dot(a, b);
        if (dot < 0f) b = new Quaternion(-b.X, -b.Y, -b.Z, -b.W);
        return Quaternion.Normalize(Quaternion.Slerp(a, b, Clamp(t, 0f, 1f)));
    }

    public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Clamp(t, 0f, 1f);

    public static float DistanceSquared(Vector3 a, Vector3 b) => (a - b).LengthSquared();

    public static Vector3 NormalizeOrZero(Vector3 v)
    {
        float len = v.Length();
        return len > 1e-6f ? v / len : Vector3.Zero;
    }

    public static float WrapAngleRadians(float angle)
    {
        while (angle > MathF.PI) angle -= 2f * MathF.PI;
        while (angle < -MathF.PI) angle += 2f * MathF.PI;
        return angle;
    }
}
