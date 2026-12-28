using System.Numerics;
using SpaceFrontier.Core;

namespace SpaceFrontier.Networking.Protocol;

/// <summary>
/// Client input request. Never contains authoritative damage, resources or positions.
/// Validated on the host before being applied to the simulation.
/// </summary>
public sealed record PlayerCommand
{
    public long Sequence { get; set; }
    public long Nonce { get; set; }
    public double Timestamp { get; set; }
    public float Thrust { get; set; }
    public Vector3 Strafe { get; set; }
    public Vector3 Rotation { get; set; }
    public bool Boost { get; set; }
    public bool Fire { get; set; }
    public EntityId? TargetId { get; set; }
    /// <summary>When true, inputs steer the 1.80 m avatar inside the ship rather than the ship itself.</summary>
    public bool AvatarControl { get; set; }
    public bool ToggleAvatar { get; set; }

    public static PlayerCommand Empty { get; } = new();

    public PlayerCommand Validate()
    {
        float thrust = SpaceMath.Clamp(Thrust, -1f, 1f);
        var strafe = SpaceMath.ClampComponents(Strafe, -1f, 1f);
        var rotation = SpaceMath.ClampComponents(Rotation, -1f, 1f);
        if (strafe.Length() > 1f) strafe = SpaceMath.NormalizeOrZero(strafe);
        if (rotation.Length() > 1f) rotation = SpaceMath.NormalizeOrZero(rotation);
        // Each axis is a single byte-ish value; reject NaN/Infinity explicitly.
        static bool Bad(float v) => float.IsNaN(v) || float.IsInfinity(v);
        if (Bad(thrust) || Bad(strafe.X) || Bad(strafe.Y) || Bad(strafe.Z) ||
            Bad(rotation.X) || Bad(rotation.Y) || Bad(rotation.Z))
            return Empty;
        return new PlayerCommand
        {
            Sequence = Math.Max(0, Sequence),
            Nonce = Nonce,
            Timestamp = Timestamp,
            Thrust = thrust,
            Strafe = strafe,
            Rotation = rotation,
            Boost = Boost,
            Fire = Fire,
            TargetId = TargetId,
            AvatarControl = AvatarControl,
            ToggleAvatar = ToggleAvatar
        };
    }
}

public sealed record BuildRequest(EntityId ActorId, string ModuleType, string OperationId);
public sealed record JoinRequest(string PlayerName, Guid ReconnectToken);
public sealed record JoinResponse(bool Accepted, long PeerId, string PlayerId, string Reason, int PlayerCount);
