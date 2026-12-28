using System.Globalization;

namespace SpaceFrontier.DedicatedServer;

public sealed class ServerConfiguration
{
    public string ServerName { get; set; } = "SpaceFrontier";
    public string WorldId { get; set; } = "default";
    public string BindAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 27015;
    public int MaxPlayers { get; set; } = 10;
    public int TickRate { get; set; } = 20;
    public int AutosaveIntervalSeconds { get; set; } = 60;
    public int SaveSlot { get; set; } = 1;
    public string DatabasePath { get; set; } = "Database/spacefrontier.db";
    public string BackupDirectory { get; set; } = "Backups";
    public string LogDirectory { get; set; } = "Logs";
    public string LogLevel { get; set; } = "Info";
    public bool AllowNewPlayers { get; set; } = true;
    public bool MaintenanceMode { get; set; } = false;
    public string ServerPassword { get; set; } = ""; // optional; empty disables
    public bool AutoRestart { get; set; } = false;

    public static ServerConfiguration Load(string path)
    {
        var cfg = new ServerConfiguration();
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            File.WriteAllText(path, cfg.ToIni());
            return cfg;
        }

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();
            switch (key.ToLowerInvariant())
            {
                case "server_name": cfg.ServerName = value; break;
                case "world_id": cfg.WorldId = value; break;
                case "bind_address": cfg.BindAddress = value; break;
                case "port": cfg.Port = ParseInt(value, cfg.Port); break;
                case "max_players": cfg.MaxPlayers = Math.Clamp(ParseInt(value, cfg.MaxPlayers), 1, 10); break;
                case "tick_rate": cfg.TickRate = Math.Clamp(ParseInt(value, cfg.TickRate), 5, 60); break;
                case "autosave_interval": cfg.AutosaveIntervalSeconds = Math.Clamp(ParseInt(value, cfg.AutosaveIntervalSeconds), 10, 3600); break;
                case "save_slot": cfg.SaveSlot = Math.Clamp(ParseInt(value, cfg.SaveSlot), 1, 5); break;
                case "database_path": cfg.DatabasePath = value; break;
                case "backup_directory": cfg.BackupDirectory = value; break;
                case "log_directory": cfg.LogDirectory = value; break;
                case "log_level": cfg.LogLevel = value; break;
                case "allow_new_players": cfg.AllowNewPlayers = ParseBool(value, cfg.AllowNewPlayers); break;
                case "maintenance_mode": cfg.MaintenanceMode = ParseBool(value, cfg.MaintenanceMode); break;
                case "server_password": cfg.ServerPassword = value; break;
                case "auto_restart": cfg.AutoRestart = ParseBool(value, cfg.AutoRestart); break;
            }
        }
        cfg.MaxPlayers = Math.Clamp(cfg.MaxPlayers, 1, 10);
        return cfg;
    }

    public string ToIni() => $"""
# SPACE FRONTIER Dedicated Server configuration
server_name={ServerName}
world_id={WorldId}
bind_address={BindAddress}
port={Port}
max_players={MaxPlayers}
tick_rate={TickRate}
autosave_interval={AutosaveIntervalSeconds}
save_slot={SaveSlot}
database_path={DatabasePath}
backup_directory={BackupDirectory}
log_directory={LogDirectory}
log_level={LogLevel}
allow_new_players={AllowNewPlayers.ToString().ToLowerInvariant()}
maintenance_mode={MaintenanceMode.ToString().ToLowerInvariant()}
server_password={ServerPassword}
auto_restart={AutoRestart.ToString().ToLowerInvariant()}
""";

    private static int ParseInt(string value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : fallback;
    private static bool ParseBool(string value, bool fallback) =>
        bool.TryParse(value, out var b) ? b : fallback;
}
