namespace SpaceFrontier.Networking;

/// <summary>Packet-level replay protection. Tracks recent nonces per peer and rejects duplicates.</summary>
public sealed class ReplayGuard
{
    private readonly Dictionary<long, HashSet<long>> _seenNonces = new();
    private readonly int _maxNoncesPerPeer;
    private readonly object _sync = new();

    public ReplayGuard(int maxNoncesPerPeer = 256)
    {
        _maxNoncesPerPeer = maxNoncesPerPeer;
    }

    public bool Accept(long peerId, long nonce)
    {
        if (nonce == 0) return true; // legacy clients without nonce
        lock (_sync)
        {
            if (!_seenNonces.TryGetValue(peerId, out var set))
            {
                _seenNonces[peerId] = set = new HashSet<long>();
            }
            if (set.Contains(nonce)) return false;
            set.Add(nonce);
            if (set.Count > _maxNoncesPerPeer)
            {
                // Evict oldest (HashSet has no ordering, so clear and keep recent)
                set.Clear();
                set.Add(nonce);
            }
            return true;
        }
    }

    public void RemovePeer(long peerId)
    {
        lock (_sync) _seenNonces.Remove(peerId);
    }
}
