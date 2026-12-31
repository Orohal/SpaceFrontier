using System.Numerics;
using System.Text;
using SpaceFrontier.Combat;
using SpaceFrontier.Core;
using SpaceFrontier.Ships;

namespace SpaceFrontier.Networking.Protocol;

/// <summary>Compact binary codec for Godot RPC byte[] payloads. Godot-independent and unit-tested.</summary>
public static class NetworkCodec
{
    public static byte[] Encode(PlayerCommand c)
    {
        using var ms = new MemoryStream();
        using var w = NewWriter(ms);
        w.Write(c.Sequence);
        w.Write(c.Nonce);
        w.Write(c.Timestamp);
        w.Write(c.Thrust);
        WriteVec3(w, c.Strafe);
        WriteVec3(w, c.Rotation);
        w.Write(c.Boost);
        w.Write(c.Fire);
        w.Write(c.AvatarControl);
        w.Write(c.ToggleAvatar);
        w.Write(c.TargetId.HasValue);
        if (c.TargetId.HasValue) w.Write(c.TargetId.Value.Value.ToByteArray());
        return ms.ToArray();
    }

    public static PlayerCommand DecodeCommand(byte[] data)
    {
        using var r = NewReader(data);
        var c = new PlayerCommand
        {
            Sequence = r.ReadInt64(),
            Nonce = r.ReadInt64(),
            Timestamp = r.ReadDouble(),
            Thrust = r.ReadSingle(),
            Strafe = ReadVec3(r),
            Rotation = ReadVec3(r),
            Boost = r.ReadBoolean(),
            Fire = r.ReadBoolean(),
            AvatarControl = r.ReadBoolean(),
            ToggleAvatar = r.ReadBoolean()
        };
        if (r.ReadBoolean()) c.TargetId = new EntityId(new Guid(r.ReadBytes(16)));
        return c;
    }

    public static byte[] Encode(WorldDelta d)
    {
        using var ms = new MemoryStream();
        using var w = NewWriter(ms);
        w.Write(d.Tick);
        w.Write(d.WorldTime);
        w.Write(d.ResourcesHash);
        w.Write(d.ChangedShips.Count);
        foreach (var s in d.ChangedShips) WriteShip(w, s);
        w.Write(d.RemovedShips.Count);
        foreach (var id in d.RemovedShips) w.Write(id.Value.ToByteArray());
        w.Write(d.Projectiles.Count);
        foreach (var p in d.Projectiles) WriteProjectile(w, p);
        w.Write(d.Explosions.Count);
        foreach (var e in d.Explosions)
        {
            w.Write(e.Id.Value.ToByteArray());
            WriteVec3(w, e.Position);
            w.Write(e.Radius); w.Write(e.Strength); w.Write(e.TimeLeft);
        }
        w.Write(d.Events.Count);
        foreach (var ev in d.Events) w.Write(ev);
        w.Write(d.Avatars?.Count ?? 0);
        foreach (var a in d.Avatars ?? [])
        {
            w.Write(a.PlayerId.Value.ToByteArray());
            w.Write(a.Position.X); w.Write(a.Position.Y); w.Write(a.Position.Z);
            w.Write(a.Orientation.X); w.Write(a.Orientation.Y); w.Write(a.Orientation.Z); w.Write(a.Orientation.W);
            w.Write(a.Active); w.Write(a.HasAvatar); w.Write(a.Pitch);
        }
        return ms.ToArray();
    }

    public static WorldDelta DecodeDelta(byte[] data)
    {
        using var r = NewReader(data);
        long tick = r.ReadInt64();
        double time = r.ReadDouble();
        int resHash = r.ReadInt32();

        int shipCount = r.ReadInt32();
        var ships = new List<ShipState>(shipCount);
        for (int i = 0; i < shipCount; i++) ships.Add(ReadShip(r));

        int removedCount = r.ReadInt32();
        var removed = new List<EntityId>(removedCount);
        for (int i = 0; i < removedCount; i++) removed.Add(new EntityId(new Guid(r.ReadBytes(16))));

        int projCount = r.ReadInt32();
        var projectiles = new List<ProjectileState>(projCount);
        for (int i = 0; i < projCount; i++) projectiles.Add(ReadProjectile(r));

        int expCount = r.ReadInt32();
        var explosions = new List<ExplosionState>(expCount);
        for (int i = 0; i < expCount; i++)
            explosions.Add(new ExplosionState(
                new EntityId(new Guid(r.ReadBytes(16))), ReadVec3(r), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));

        int evCount = r.ReadInt32();
        var events = new List<string>(evCount);
        for (int i = 0; i < evCount; i++) events.Add(r.ReadString());

        int avatarCount = r.ReadInt32();
        var avatars = new List<AvatarState>(avatarCount);
        for (int i = 0; i < avatarCount; i++)
        {
            var pid = new EntityId(new Guid(r.ReadBytes(16)));
            var pos = new System.Numerics.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var rot = new System.Numerics.Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            avatars.Add(new AvatarState(pid, pos, rot, r.ReadBoolean(), r.ReadBoolean(), r.ReadSingle()));
        }

        return new WorldDelta(tick, time, resHash, ships, removed, projectiles, explosions, events, avatars);
    }

    private static void WriteShip(BinaryWriter w, ShipState s)
    {
        w.Write(s.Id.Value.ToByteArray());
        w.Write(s.OwnerId.Value.ToByteArray());
        w.Write(s.DefinitionId ?? "");
        w.Write(s.Name ?? "");
        w.Write(s.FactionId ?? "");
        byte flags = (byte)((s.IsPlayerControlled ? 1 : 0) | (s.IsNpc ? 2 : 0) | (s.TargetId.HasValue ? 4 : 0));
        w.Write(flags);
        WriteVec3(w, s.Position);
        w.Write(s.Orientation.X); w.Write(s.Orientation.Y); w.Write(s.Orientation.Z); w.Write(s.Orientation.W);
        WriteVec3(w, s.Velocity);
        WriteVec3(w, s.AngularVelocity);
        w.Write(s.Hull); w.Write(s.Shield); w.Write(s.Energy);
        w.Write(s.Version);
        if (s.TargetId.HasValue) w.Write(s.TargetId.Value.Value.ToByteArray());
    }

    private static ShipState ReadShip(BinaryReader r)
    {
        var s = new ShipState
        {
            Id = new EntityId(new Guid(r.ReadBytes(16))),
            OwnerId = new EntityId(new Guid(r.ReadBytes(16))),
            DefinitionId = r.ReadString(),
            Name = r.ReadString(),
            FactionId = r.ReadString()
        };
        byte flags = r.ReadByte();
        s.IsPlayerControlled = (flags & 1) != 0;
        s.IsNpc = (flags & 2) != 0;
        s.Position = ReadVec3(r);
        s.Orientation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        s.Velocity = ReadVec3(r);
        s.AngularVelocity = ReadVec3(r);
        s.Hull = r.ReadSingle(); s.Shield = r.ReadSingle(); s.Energy = r.ReadSingle();
        s.Version = r.ReadInt32();
        if ((flags & 4) != 0) s.TargetId = new EntityId(new Guid(r.ReadBytes(16)));
        return s;
    }

    private static void WriteProjectile(BinaryWriter w, ProjectileState p)
    {
        w.Write(p.Id.Value.ToByteArray());
        w.Write(p.OwnerId.Value.ToByteArray());
        w.Write((byte)p.WeaponType);
        WriteVec3(w, p.Position);
        WriteVec3(w, p.Velocity);
        w.Write(p.Damage); w.Write(p.ShieldMultiplier); w.Write(p.Radius); w.Write(p.Range);
    }

    private static ProjectileState ReadProjectile(BinaryReader r)
    {
        return new ProjectileState
        {
            Id = new EntityId(new Guid(r.ReadBytes(16))),
            OwnerId = new EntityId(new Guid(r.ReadBytes(16))),
            WeaponType = (WeaponType)r.ReadByte(),
            Position = ReadVec3(r),
            Velocity = ReadVec3(r),
            Damage = r.ReadSingle(), ShieldMultiplier = r.ReadSingle(),
            Radius = r.ReadSingle(), Range = r.ReadSingle()
        };
    }

    private static void WriteVec3(BinaryWriter w, Vector3 v)
    {
        w.Write(v.X); w.Write(v.Y); w.Write(v.Z);
    }

    private static Vector3 ReadVec3(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private static BinaryWriter NewWriter(Stream s) => new(s, Encoding.UTF8, leaveOpen: true);
    private static BinaryReader NewReader(byte[] data) => new(new MemoryStream(data), Encoding.UTF8, leaveOpen: false);
}
