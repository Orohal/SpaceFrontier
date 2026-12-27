using Godot;

namespace SpaceFrontier.Networking;

/// <summary>Lightweight event bus for replicated world events, lobby status and UI notifications.</summary>
public partial class NetworkEventSystem : Node
{
    public event Action<string>? EventPublished;
    private readonly Queue<string> _pending = new();

    public void Publish(string message)
    {
        _pending.Enqueue(message);
        EventPublished?.Invoke(message);
    }

    public void PublishMany(IEnumerable<string> messages)
    {
        foreach (var m in messages) Publish(m);
    }

    public string[] Drain()
    {
        var result = new string[_pending.Count];
        for (int i = 0; i < result.Length; i++) result[i] = _pending.Dequeue();
        return result;
    }
}
