using System.Numerics;
using SpaceFrontier.Core;

namespace SpaceFrontier.Networking.Sync;

public sealed record TransformSample(double Time, Vector3 Position, Quaternion Orientation, Vector3 Velocity);

/// <summary>
/// Buffer-and-blend interpolation for remote ships. Renders ~100 ms in the past
/// to hide jitter and packet loss, with short extrapolation when a sample is late.
/// </summary>
public sealed class Interpolator
{
    private readonly List<TransformSample> _samples = [];
    private readonly double _interpolationDelay;
    private readonly double _maxExtrapolation;
    private Vector3 _smoothedVelocity;
    private bool _hasSmoothedVelocity;

    public Interpolator(double interpolationDelay = 0.12, double maxExtrapolation = 0.2)
    {
        _interpolationDelay = interpolationDelay;
        _maxExtrapolation = maxExtrapolation;
    }

    public void AddSample(TransformSample sample)
    {
        _samples.Add(sample);
        _samples.Sort((a, b) => a.Time.CompareTo(b.Time));
        while (_samples.Count > 24) _samples.RemoveAt(0);
    }

    public (Vector3 Position, Quaternion Orientation) Evaluate(double renderTime)
    {
        if (_samples.Count == 0) return (Vector3.Zero, Quaternion.Identity);
        double target = renderTime - _interpolationDelay;

        if (target <= _samples[0].Time)
            return (_samples[0].Position, _samples[0].Orientation);

        for (int i = 0; i < _samples.Count - 1; i++)
        {
            var a = _samples[i];
            var b = _samples[i + 1];
            if (target >= a.Time && target <= b.Time)
            {
                double span = b.Time - a.Time;
                float t = span > 1e-6 ? (float)((target - a.Time) / span) : 1f;
                return (SpaceMath.Lerp(a.Position, b.Position, t), SpaceMath.Slerp(a.Orientation, b.Orientation, t));
            }
        }

        var last = _samples[^1];
        double overshoot = Math.Min(_maxExtrapolation, target - last.Time);
        // Velocity smoothing: blend toward last known velocity to reduce jitter.
        if (!_hasSmoothedVelocity)
        {
            _smoothedVelocity = last.Velocity;
            _hasSmoothedVelocity = true;
        }
        else
        {
            _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, last.Velocity, 0.3f);
        }
        Vector3 extrapolated = last.Position + _smoothedVelocity * (float)overshoot;
        // Clamp extrapolation to maxExtrapolation distance.
        Vector3 delta = extrapolated - last.Position;
        float maxDist = last.Velocity.Length() * (float)_maxExtrapolation + 1f;
        if (delta.Length() > maxDist)
            extrapolated = last.Position + (delta.Length() > 0.001f ? delta / delta.Length() * maxDist : Vector3.Zero);
        return (extrapolated, last.Orientation);
    }

    public void Clear() { _samples.Clear(); _hasSmoothedVelocity = false; }
}
