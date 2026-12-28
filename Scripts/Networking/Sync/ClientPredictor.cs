using System.Numerics;
using SpaceFrontier.Networking.Protocol;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Networking.Sync;

/// <summary>
/// Client-side prediction with server reconciliation.
/// Keeps a ring of unacknowledged input commands; when an authoritative snapshot arrives,
/// rewinds to the acknowledged sequence and replays the remaining local inputs.
/// </summary>
public sealed class ClientPredictor
{
    private readonly List<(long Sequence, PlayerCommand Command)> _pending = [];
    private long _lastAckedSequence;
    private Vector3 _displayPosition;
    private Quaternion _displayOrientation;
    private bool _hasDisplay;

    public long LastAckedSequence => _lastAckedSequence;
    public int PendingCount => _pending.Count;

    public void Record(long sequence, PlayerCommand command)
    {
        if (sequence <= _lastAckedSequence) return;
        _pending.Add((sequence, command.Validate()));
        while (_pending.Count > 128) _pending.RemoveAt(0);
    }

    public void Reconcile(ShipState authoritativeShip, long ackedSequence, float dt)
    {
        _lastAckedSequence = Math.Max(_lastAckedSequence, ackedSequence);
        _pending.RemoveAll(p => p.Sequence <= _lastAckedSequence);

        var predicted = CloneShip(authoritativeShip);
        foreach (var (_, command) in _pending)
            if (!command.AvatarControl)
                ShipPhysics.Integrate(predicted, command, dt);
    }

    public ShipState Predict(ShipState authoritativeShip, long ackedSequence, float dt)
    {
        _lastAckedSequence = Math.Max(_lastAckedSequence, ackedSequence);
        _pending.RemoveAll(p => p.Sequence <= _lastAckedSequence);
        var predicted = CloneShip(authoritativeShip);
        foreach (var (_, command) in _pending)
            if (!command.AvatarControl)
                ShipPhysics.Integrate(predicted, command, dt);
        return predicted;
    }

    public void Reset() { _pending.Clear(); _lastAckedSequence = 0; _hasDisplay = false; }

    /// <summary>
    /// Smoothly blends the display transform toward the predicted state to avoid visual snapping
    /// during server reconciliation. Returns the blended transform.
    /// </summary>
    public (Vector3 Position, Quaternion Orientation) SmoothDisplay(Vector3 predicted, Quaternion predictedRot, float blendSpeed, float dt)
    {
        if (!_hasDisplay)
        {
            _displayPosition = predicted;
            _displayOrientation = predictedRot;
            _hasDisplay = true;
            return (predicted, predictedRot);
        }
        float t = MathF.Min(1f, blendSpeed * dt);
        _displayPosition = SpaceMath.Lerp(_displayPosition, predicted, t);
        _displayOrientation = SpaceMath.Slerp(_displayOrientation, predictedRot, t);
        return (_displayPosition, _displayOrientation);
    }

    private static ShipState CloneShip(ShipState s) => new()
    {
        Id = s.Id, OwnerId = s.OwnerId, DefinitionId = s.DefinitionId,
        Position = s.Position, Orientation = s.Orientation,
        Velocity = s.Velocity, AngularVelocity = s.AngularVelocity,
        Hull = s.Hull, Shield = s.Shield, Energy = s.Energy
    };
}



