namespace SpaceFrontier.Networking;

/// <summary>Connection attempt rate limiter to prevent brute-force and connection flooding.</summary>
public sealed class ConnectionGuard
{
    private readonly Dictionary<string, (int Attempts, DateTime WindowStart)> _attempts = new();
    private readonly int _maxAttemptsPerWindow;
    private readonly TimeSpan _window;
    private readonly object _sync = new();

    public ConnectionGuard(int maxAttemptsPerWindow = 5, int windowSeconds = 60)
    {
        _maxAttemptsPerWindow = maxAttemptsPerWindow;
        _window = TimeSpan.FromSeconds(windowSeconds);
    }

    public bool AllowConnection(string remoteAddress)
    {
        lock (_sync)
        {
            var now = DateTime.UtcNow;
            if (_attempts.TryGetValue(remoteAddress, out var state))
            {
                if (now - state.WindowStart > _window)
                {
                    _attempts[remoteAddress] = (1, now);
                    return true;
                }
                if (state.Attempts >= _maxAttemptsPerWindow)
                    return false;
                _attempts[remoteAddress] = (state.Attempts + 1, state.WindowStart);
                return true;
            }
            _attempts[remoteAddress] = (1, now);
            return true;
        }
    }

    public void Reset(string remoteAddress)
    {
        lock (_sync) _attempts.Remove(remoteAddress);
    }
}
