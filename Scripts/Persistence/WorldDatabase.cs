using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SpaceFrontier.Networking.Protocol;

namespace SpaceFrontier.Persistence;

/// <summary>
/// SQLite-backed authoritative world store.
/// Writes happen into a temporary database inside a transaction, are verified with
/// PRAGMA integrity_check, then atomically replace the live file. A timestamped backup
/// of the previous valid state is kept before replacement.
/// </summary>
public sealed class WorldDatabase : IDisposable
{
    public const int CurrentSchemaVersion = 1;
    private readonly string _path;
    private readonly string _backupDir;
    private readonly int _maxBackups;

    public string DatabasePath => _path;

    public int Slot { get; }
    public WorldDatabase(string path, int slot = 1, int maxBackups = 5)
    {
        Slot = Math.Clamp(slot, 1, 5);
        string dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string baseName = Path.GetFileNameWithoutExtension(path);
        _path = Path.Combine(dir, $"{baseName}_slot{Slot}.sqlite");
        _backupDir = Path.Combine(dir, "Backups", $"slot{Slot}");
        _maxBackups = maxBackups;
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(_backupDir);
    }

    public bool Exists => File.Exists(_path);

    public void InitializeEmpty()
    {
        string tmp = _path + ".tmp";
        DeleteIfExists(tmp);
        using (var conn = Open(tmp))
        {
            using var tx = conn.BeginTransaction();
            ApplySchema(conn, tx);
            tx.Commit();
        }
        Promote(tmp);
    }

    public void Save(WorldSnapshot snapshot)
    {
        string tmp = _path + ".tmp";
        DeleteIfExists(tmp);

        using (var conn = Open(tmp))
        {
            using var tx = conn.BeginTransaction();
            ApplySchema(conn, tx);
            WriteSnapshot(conn, tx, snapshot);
            tx.Commit();
            string integrity = QuerySingle(conn, "PRAGMA integrity_check;");
            if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"SQLite integrity check failed: {integrity}");
        }
        // Ensure SQLite releases file handles before we move/copy.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Thread.Sleep(10);

        if (File.Exists(_path))
            CreateBackup();
        // Retry promote in case of transient file locks on Windows.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Promote(tmp);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 4) throw;
                Thread.Sleep(50 * (attempt + 1));
            }
        }
    }

    public WorldSnapshot Load()
    {
        if (!File.Exists(_path))
            throw new FileNotFoundException("Kein Spielstand vorhanden.", _path);

        VerifyHeader(_path);
        using var conn = Open(_path);
        string integrity = QuerySingle(conn, "PRAGMA integrity_check;");
        if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Spielstand beschädigt (integrity_check: {integrity}).");
        Migrate(conn);
        return ReadSnapshot(conn);
    }

    public bool TryLoad(out WorldSnapshot? snapshot)
    {
        try { snapshot = Load(); return true; }
        catch (Exception ex) when (ex is InvalidDataException or SqliteException or FormatException)
        {
            snapshot = null;
            return false;
        }
    }

    public IReadOnlyList<string> ListBackups() =>
        Directory.Exists(_backupDir)
            ? Directory.GetFiles(_backupDir, "*.sqlite").OrderByDescending(File.GetLastWriteTimeUtc).ToArray()
            : [];

    public WorldSnapshot LoadBackup(string backupPath)
    {
        VerifyHeader(backupPath);
        using var conn = Open(backupPath);
        string integrity = QuerySingle(conn, "PRAGMA integrity_check;");
        if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Backup ist beschädigt.");
        return ReadSnapshot(conn);
    }

    public void RestoreFromBackup(string backupPath)
    {
        var backup = LoadBackup(backupPath);
        Save(backup);
    }

    private SqliteConnection Open(string path)
    {
        // Pooling=False is required on Windows so connections release file handles before atomic File.Move.
        var conn = new SqliteConnection($"Data Source={path};Mode=ReadWriteCreate;Cache=Shared;Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL;";
        cmd.ExecuteNonQuery();
        return conn;
    }

    private static void ApplySchema(SqliteConnection conn, SqliteTransaction tx)
    {
        Exec(conn, tx, """
            CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS players (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, peer_id INTEGER NOT NULL, role INTEGER NOT NULL,
                active_ship_id TEXT NOT NULL, kills INTEGER NOT NULL, missions_completed INTEGER NOT NULL,
                reconnect_token TEXT NOT NULL, last_seen TEXT NOT NULL, connected INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS station (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, faction_id TEXT NOT NULL,
                pos_x REAL NOT NULL, pos_y REAL NOT NULL, pos_z REAL NOT NULL, hull REAL NOT NULL, shield REAL NOT NULL);
            CREATE TABLE IF NOT EXISTS station_modules (
                id TEXT PRIMARY KEY, station_id TEXT NOT NULL, type TEXT NOT NULL, level INTEGER NOT NULL,
                pos_x REAL NOT NULL, pos_y REAL NOT NULL, pos_z REAL NOT NULL, build_progress REAL NOT NULL);
            CREATE TABLE IF NOT EXISTS resources (key TEXT PRIMARY KEY, amount INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS ships (
                id TEXT PRIMARY KEY, owner_id TEXT NOT NULL, definition_id TEXT NOT NULL, name TEXT NOT NULL,
                faction_id TEXT NOT NULL, is_player INTEGER NOT NULL, is_npc INTEGER NOT NULL,
                pos_x REAL NOT NULL, pos_y REAL NOT NULL, pos_z REAL NOT NULL,
                rot_x REAL NOT NULL, rot_y REAL NOT NULL, rot_z REAL NOT NULL, rot_w REAL NOT NULL,
                vel_x REAL NOT NULL, vel_y REAL NOT NULL, vel_z REAL NOT NULL,
                ang_x REAL NOT NULL, ang_y REAL NOT NULL, ang_z REAL NOT NULL,
                hull REAL NOT NULL, shield REAL NOT NULL, energy REAL NOT NULL,
                subsystems_json TEXT NOT NULL, target_id TEXT);
            CREATE TABLE IF NOT EXISTS technologies (key TEXT PRIMARY KEY, value REAL NOT NULL);
            CREATE TABLE IF NOT EXISTS relations (faction_id TEXT PRIMARY KEY, relation REAL NOT NULL);
            CREATE TABLE IF NOT EXISTS missions (mission_id TEXT PRIMARY KEY, progress_json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS audit_log (
                id INTEGER PRIMARY KEY AUTOINCREMENT, tick INTEGER NOT NULL, timestamp TEXT NOT NULL,
                actor TEXT NOT NULL, action TEXT NOT NULL, target TEXT NOT NULL,
                allowed INTEGER NOT NULL, details TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS events (id INTEGER PRIMARY KEY AUTOINCREMENT, message TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS operation_ledger (operation_id TEXT PRIMARY KEY, tick INTEGER NOT NULL);
            """);
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR REPLACE INTO meta(key, value) VALUES('schema_version', @v);";
        cmd.Parameters.AddWithValue("@v", CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }

    private static void Migrate(SqliteConnection conn)
    {
        string version = QuerySingle(conn, "SELECT value FROM meta WHERE key='schema_version';");
        int parsed = int.TryParse(version, out var v) ? v : 0;
        if (parsed > CurrentSchemaVersion)
            throw new InvalidDataException($"Spielstand-Version {parsed} ist neuer als unterstützte Version {CurrentSchemaVersion}.");
        if (parsed < CurrentSchemaVersion)
        {
            using var tx = conn.BeginTransaction();
            ApplySchema(conn, tx); // Additive migration for future versions.
            tx.Commit();
        }
    }

    private static void WriteSnapshot(SqliteConnection conn, SqliteTransaction tx, WorldSnapshot s)
    {
        void Set(string sql, Action<SqliteCommand> bind)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            bind(cmd);
            cmd.ExecuteNonQuery();
        }

        Set("INSERT OR REPLACE INTO meta(key,value) VALUES('tick',@v);", c => c.Parameters.AddWithValue("@v", s.Tick.ToString()));
        Set("INSERT OR REPLACE INTO meta(key,value) VALUES('world_time',@v);", c => c.Parameters.AddWithValue("@v", s.WorldTime.ToString("R", CultureInfo.InvariantCulture)));
        Set("INSERT OR REPLACE INTO meta(key,value) VALUES('saved_at',@v);", c => c.Parameters.AddWithValue("@v", s.SavedAt.ToString("O")));
        Set("INSERT OR REPLACE INTO meta(key,value) VALUES('frozen',@v);", c => c.Parameters.AddWithValue("@v", s.WorldFrozen ? "1" : "0"));
        Set("INSERT OR REPLACE INTO meta(key,value) VALUES('schema_version',@v);", c => c.Parameters.AddWithValue("@v", CurrentSchemaVersion.ToString()));

        Set("DELETE FROM players;", _ => { });
        foreach (var p in s.Players)
            Set("INSERT INTO players VALUES(@id,@name,@peer,@role,@ship,@kills,@missions,@token,@seen,@connected);", c =>
            {
                c.Parameters.AddWithValue("@id", p.Id.ToString());
                c.Parameters.AddWithValue("@name", p.Name);
                c.Parameters.AddWithValue("@peer", p.PeerId);
                c.Parameters.AddWithValue("@role", (int)p.Role);
                c.Parameters.AddWithValue("@ship", p.ActiveShipId.ToString());
                c.Parameters.AddWithValue("@kills", p.Kills);
                c.Parameters.AddWithValue("@missions", p.MissionsCompleted);
                c.Parameters.AddWithValue("@token", p.ReconnectToken.ToString());
                c.Parameters.AddWithValue("@seen", p.LastSeen.ToString("O"));
                c.Parameters.AddWithValue("@connected", p.Connected ? 1 : 0);
            });

        Set("DELETE FROM station;", _ => { });
        Set("INSERT INTO station VALUES(@id,@name,@faction,@x,@y,@z,@hull,@shield);", c =>
        {
            c.Parameters.AddWithValue("@id", s.Station.Id.ToString());
            c.Parameters.AddWithValue("@name", s.Station.Name);
            c.Parameters.AddWithValue("@faction", s.Station.FactionId);
            c.Parameters.AddWithValue("@x", s.Station.Position.X);
            c.Parameters.AddWithValue("@y", s.Station.Position.Y);
            c.Parameters.AddWithValue("@z", s.Station.Position.Z);
            c.Parameters.AddWithValue("@hull", s.Station.Hull);
            c.Parameters.AddWithValue("@shield", s.Station.Shield);
        });

        Set("DELETE FROM station_modules;", _ => { });
        foreach (var m in s.Station.Modules)
            Set("INSERT INTO station_modules VALUES(@id,@station,@type,@level,@x,@y,@z,@progress);", c =>
            {
                c.Parameters.AddWithValue("@id", m.Id.ToString());
                c.Parameters.AddWithValue("@station", s.Station.Id.ToString());
                c.Parameters.AddWithValue("@type", m.Type.ToString());
                c.Parameters.AddWithValue("@level", m.Level);
                c.Parameters.AddWithValue("@x", m.Position.X);
                c.Parameters.AddWithValue("@y", m.Position.Y);
                c.Parameters.AddWithValue("@z", m.Position.Z);
                c.Parameters.AddWithValue("@progress", m.BuildProgress);
            });

        Set("DELETE FROM resources;", _ => { });
        Set("INSERT INTO resources VALUES('alloy',@v);", c => c.Parameters.AddWithValue("@v", s.Resources.Alloy));
        Set("INSERT INTO resources VALUES('crystal',@v);", c => c.Parameters.AddWithValue("@v", s.Resources.Crystal));
        Set("INSERT INTO resources VALUES('fuel',@v);", c => c.Parameters.AddWithValue("@v", s.Resources.Fuel));
        Set("INSERT INTO resources VALUES('energycells',@v);", c => c.Parameters.AddWithValue("@v", s.Resources.EnergyCells));
        Set("INSERT INTO resources VALUES('researchdata',@v);", c => c.Parameters.AddWithValue("@v", s.Resources.ResearchData));

        Set("DELETE FROM ships;", _ => { });
        foreach (var sh in s.Ships)
            Set("INSERT INTO ships VALUES(@id,@owner,@def,@name,@faction,@player,@npc,@px,@py,@pz,@rx,@ry,@rz,@rw,@vx,@vy,@vz,@ax,@ay,@az,@hull,@shield,@energy,@subs,@target);", c =>
            {
                c.Parameters.AddWithValue("@id", sh.Id.ToString());
                c.Parameters.AddWithValue("@owner", sh.OwnerId.ToString());
                c.Parameters.AddWithValue("@def", sh.DefinitionId);
                c.Parameters.AddWithValue("@name", sh.Name);
                c.Parameters.AddWithValue("@faction", sh.FactionId);
                c.Parameters.AddWithValue("@player", sh.IsPlayerControlled ? 1 : 0);
                c.Parameters.AddWithValue("@npc", sh.IsNpc ? 1 : 0);
                c.Parameters.AddWithValue("@px", sh.Position.X); c.Parameters.AddWithValue("@py", sh.Position.Y); c.Parameters.AddWithValue("@pz", sh.Position.Z);
                c.Parameters.AddWithValue("@rx", sh.Orientation.X); c.Parameters.AddWithValue("@ry", sh.Orientation.Y);
                c.Parameters.AddWithValue("@rz", sh.Orientation.Z); c.Parameters.AddWithValue("@rw", sh.Orientation.W);
                c.Parameters.AddWithValue("@vx", sh.Velocity.X); c.Parameters.AddWithValue("@vy", sh.Velocity.Y); c.Parameters.AddWithValue("@vz", sh.Velocity.Z);
                c.Parameters.AddWithValue("@ax", sh.AngularVelocity.X); c.Parameters.AddWithValue("@ay", sh.AngularVelocity.Y); c.Parameters.AddWithValue("@az", sh.AngularVelocity.Z);
                c.Parameters.AddWithValue("@hull", sh.Hull); c.Parameters.AddWithValue("@shield", sh.Shield); c.Parameters.AddWithValue("@energy", sh.Energy);
                c.Parameters.AddWithValue("@subs", JsonSerializer.Serialize(sh.Subsystems));
                c.Parameters.AddWithValue("@target", (object?)sh.TargetId?.ToString() ?? DBNull.Value);
            });

        Set("DELETE FROM technologies;", _ => { });
        foreach (var (k, v) in s.Technologies)
            Set("INSERT INTO technologies VALUES(@k,@v);", c => { c.Parameters.AddWithValue("@k", k); c.Parameters.AddWithValue("@v", v); });

        Set("DELETE FROM relations;", _ => { });
        foreach (var (k, v) in s.Relations)
            Set("INSERT INTO relations VALUES(@k,@v);", c => { c.Parameters.AddWithValue("@k", k); c.Parameters.AddWithValue("@v", v); });

        Set("DELETE FROM missions;", _ => { });
        foreach (var m in s.Missions)
            Set("INSERT INTO missions VALUES(@k,@v);", c => { c.Parameters.AddWithValue("@k", m.MissionId); c.Parameters.AddWithValue("@v", JsonSerializer.Serialize(m)); });

        if (s.AuditLog.Count > 0)
            foreach (var a in s.AuditLog)
                Set("INSERT INTO audit_log(tick,timestamp,actor,action,target,allowed,details) VALUES(@t,@ts,@actor,@action,@target,@allowed,@details);", c =>
                {
                    c.Parameters.AddWithValue("@t", a.Tick); c.Parameters.AddWithValue("@ts", a.Timestamp.ToString("O"));
                    c.Parameters.AddWithValue("@actor", a.ActorId); c.Parameters.AddWithValue("@action", a.Action);
                    c.Parameters.AddWithValue("@target", a.Target); c.Parameters.AddWithValue("@allowed", a.Allowed ? 1 : 0);
                    c.Parameters.AddWithValue("@details", a.Details);
                });

        Set("DELETE FROM events;", _ => { });
        foreach (var e in s.Events)
            Set("INSERT INTO events(message) VALUES(@m);", c => c.Parameters.AddWithValue("@m", e));

        Set("DELETE FROM operation_ledger;", _ => { });
        foreach (var op in s.CompletedOperations)
            Set("INSERT INTO operation_ledger VALUES(@op,@tick);", c => { c.Parameters.AddWithValue("@op", op); c.Parameters.AddWithValue("@tick", s.Tick); });
    }

    private static WorldSnapshot ReadSnapshot(SqliteConnection conn)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT key, value FROM meta;";
            using var r = cmd.ExecuteReader();
            while (r.Read()) meta[r.GetString(0)] = r.GetString(1);
        }

        var snap = new WorldSnapshot
        {
            SchemaVersion = CurrentSchemaVersion,
            Tick = long.TryParse(meta.GetValueOrDefault("tick"), out var t) ? t : 0,
            WorldTime = double.TryParse(meta.GetValueOrDefault("world_time"), NumberStyles.Float, CultureInfo.InvariantCulture, out var wt) ? wt : 0,
            SavedAt = DateTimeOffset.TryParse(meta.GetValueOrDefault("saved_at"), out var sa) ? sa : DateTimeOffset.UtcNow,
            WorldFrozen = meta.GetValueOrDefault("frozen") == "1"
        };

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM station LIMIT 1;";
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                snap.Station = new SpaceFrontier.Stations.StationState
                {
                    Id = Guid.Parse(r.GetString(0)), Name = r.GetString(1), FactionId = r.GetString(2),
                    Position = new((float)r.GetDouble(3), (float)r.GetDouble(4), (float)r.GetDouble(5)),
                    Hull = (float)r.GetDouble(6), Shield = (float)r.GetDouble(7)
                };
            }
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM station_modules;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                snap.Station.Modules.Add(new SpaceFrontier.Stations.StationModuleState
                {
                    Id = Guid.Parse(r.GetString(0)),
                    Type = Enum.Parse<SpaceFrontier.Stations.ModuleType>(r.GetString(2)),
                    Level = r.GetInt32(3),
                    Position = new((float)r.GetDouble(4), (float)r.GetDouble(5), (float)r.GetDouble(6)),
                    BuildProgress = (float)r.GetDouble(7)
                });
            }
            snap.Station.RecalculateCapacity();
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT key, amount FROM resources;";
            using var r = cmd.ExecuteReader();
            while (r.Read()) snap.Resources[r.GetString(0)] = r.GetInt32(1);
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM players;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                snap.Players.Add(new SpaceFrontier.Gameplay.PlayerState
                {
                    Id = SpaceFrontier.Core.EntityId.Parse(r.GetString(0)), Name = r.GetString(1),
                    PeerId = r.GetInt64(2), Role = (SpaceFrontier.Permissions.Role)r.GetInt32(3),
                    ActiveShipId = SpaceFrontier.Core.EntityId.Parse(r.GetString(4)),
                    Kills = r.GetInt32(5), MissionsCompleted = r.GetInt32(6),
                    ReconnectToken = Guid.Parse(r.GetString(7)),
                    LastSeen = DateTimeOffset.Parse(r.GetString(8)),
                    Connected = r.GetInt32(9) == 1
                });
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT * FROM ships;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                snap.Ships.Add(new SpaceFrontier.Ships.ShipState
                {
                    Id = SpaceFrontier.Core.EntityId.Parse(r.GetString(0)),
                    OwnerId = SpaceFrontier.Core.EntityId.Parse(r.GetString(1)),
                    DefinitionId = r.GetString(2), Name = r.GetString(3), FactionId = r.GetString(4),
                    IsPlayerControlled = r.GetInt32(5) == 1, IsNpc = r.GetInt32(6) == 1,
                    Position = new System.Numerics.Vector3((float)r.GetDouble(7), (float)r.GetDouble(8), (float)r.GetDouble(9)),
                    Orientation = new System.Numerics.Quaternion((float)r.GetDouble(10), (float)r.GetDouble(11), (float)r.GetDouble(12), (float)r.GetDouble(13)),
                    Velocity = new System.Numerics.Vector3((float)r.GetDouble(14), (float)r.GetDouble(15), (float)r.GetDouble(16)),
                    AngularVelocity = new System.Numerics.Vector3((float)r.GetDouble(17), (float)r.GetDouble(18), (float)r.GetDouble(19)),
                    Hull = (float)r.GetDouble(20), Shield = (float)r.GetDouble(21), Energy = (float)r.GetDouble(22),
                    Subsystems = JsonSerializer.Deserialize<Dictionary<string, float>>(r.GetString(23)) ?? new(),
                    TargetId = r.IsDBNull(24) ? null : SpaceFrontier.Core.EntityId.Parse(r.GetString(24))
                });
        }
        ReadPairs(conn, "SELECT key, value FROM technologies;", (k, v) => snap.Technologies[k] = float.Parse(v, CultureInfo.InvariantCulture));
        ReadPairs(conn, "SELECT faction_id, relation FROM relations;", (k, v) => snap.Relations[k] = float.Parse(v, CultureInfo.InvariantCulture));
        ReadPairs(conn, "SELECT mission_id, progress_json FROM missions;",
            (_, v) => { var m = JsonSerializer.Deserialize<SpaceFrontier.Missions.MissionProgress>(v); if (m is not null) snap.Missions.Add(m); });
        ReadPairs(conn, "SELECT operation_id, tick FROM operation_ledger;", (k, _) => snap.CompletedOperations.Add(k));
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT message FROM events ORDER BY id;";
            using var r = cmd.ExecuteReader();
            while (r.Read()) snap.Events.Add(r.GetString(0));
        }
        return snap;
    }

    private static void ReadPairs(SqliteConnection conn, string sql, Action<string, string> add)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        using var r = cmd.ExecuteReader();
        while (r.Read()) add(r.GetString(0), r.GetString(1));
    }

    private static void VerifyHeader(string path)
    {
        byte[] magic = "SQLite format 3\0"u8.ToArray();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Span<byte> header = stackalloc byte[16];
        if (fs.Read(header) != 16 || !header.SequenceEqual(magic))
            throw new InvalidDataException("Ungültiger SQLite-Dateikopf (Spielstand beschädigt).");
    }

    private static string QuerySingle(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar()) ?? "";
    }

    private static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private void CreateBackup()
    {
        string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
        string dest = Path.Combine(_backupDir, $"world_{stamp}.sqlite");
        File.Copy(_path, dest, overwrite: false);
        var backups = ListBackups();
        foreach (var old in backups.Skip(_maxBackups)) File.Delete(old);
    }

    private void Promote(string tmp)
    {
        File.Move(tmp, _path, overwrite: true);
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    public void Dispose() { }
}
