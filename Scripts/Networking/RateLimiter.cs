namespace SpaceFrontier.Networking;

/// <summary>Simple token-bucket rate limiter for per-peer RPC protection.</summary>
public sealed class RateLimiter
{
    private readonly Dictionary<long, (int Tokens, DateTime LastRefill)> _buckets = new();
    private readonly int _maxTokens;
    private readonly int _refillPerSecond;

    public RateLimiter(int maxTokens = 30, int refillPerSecond = 20)
    {
        _maxTokens = maxTokens;
        _refillPerSecond = refillPerSecond;
    }

    public bool TryConsume(long peerId)
    {
        var now = DateTime.UtcNow;
        if (!_buckets.TryGetValue(peerId, out var bucket))
        {
            _buckets[peerId] = (_maxTokens - 1, now);
            return true;
        }
        var elapsed = (now - bucket.LastRefill).TotalSeconds;
        int refill = (int)(elapsed * _refillPerSecond);
        int tokens = Math.Min(_maxTokens, bucket.Tokens + refill);
        if (tokens <= 0) return false;
        _buckets[peerId] = (tokens - 1, now);
        return true;
    }

    public void RemovePeer(long peerId) => _buckets.Remove(peerId);
}
