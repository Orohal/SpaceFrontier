namespace SpaceFrontier.DedicatedServer;

public enum ServerLogLevel { Debug, Info, Warn, Error }

public sealed class ServerLogging : IDisposable
{
    private readonly object _sync = new();
    private readonly string _directory;
    private readonly ServerLogLevel _minLevel;
    private StreamWriter? _writer;
    private string _currentPath = "";
    private long _bytes;
    private const long MaxBytes = 5 * 1024 * 1024;
    private int _index;

    public ServerLogging(string directory, string minLevel)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
        _minLevel = Enum.TryParse<ServerLogLevel>(minLevel, true, out var lvl) ? lvl : ServerLogLevel.Info;
        OpenNewFile();
    }

    public void Info(string msg) => Write(ServerLogLevel.Info, msg);
    public void Warn(string msg) => Write(ServerLogLevel.Warn, msg);
    public void Error(string msg) => Write(ServerLogLevel.Error, msg);
    public void Debug(string msg) => Write(ServerLogLevel.Debug, msg);

    public void Write(ServerLogLevel level, string message)
    {
        if (level < _minLevel) return;
        string line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        lock (_sync)
        {
            Console.WriteLine(line);
            _writer?.WriteLine(line);
            _writer?.Flush();
            _bytes += line.Length + 2;
            if (_bytes >= MaxBytes) Rotate();
        }
    }

    private void OpenNewFile()
    {
        _writer?.Dispose();
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        _currentPath = Path.Combine(_directory, $"server_{stamp}_{_index++}.log");
        _writer = new StreamWriter(File.Open(_currentPath, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = false };
        _bytes = 0;
    }

    private void Rotate()
    {
        OpenNewFile();
        // Keep last 10 log files.
        var files = Directory.GetFiles(_directory, "server_*.log").OrderByDescending(File.GetCreationTimeUtc).Skip(10).ToList();
        foreach (var f in files) { try { File.Delete(f); } catch { } }
    }

    public void Dispose()
    {
        lock (_sync) { _writer?.Dispose(); _writer = null; }
    }
}
