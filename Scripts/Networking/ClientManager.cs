using Godot;

namespace SpaceFrontier.Networking;

/// <summary>ENet client connection to the player-host.</summary>
public partial class ClientManager : Node
{
    public ENetMultiplayerPeer? Peer { get; private set; }

    public bool Connect(string address, int port)
    {
        var peer = new ENetMultiplayerPeer();
        Error err = peer.CreateClient(address, port, 2, 0, 0, 5000);
        if (err != Error.Ok)
        {
            peer.Dispose();
            GD.PrintErr($"ENet CreateClient fehlgeschlagen: {err}");
            return false;
        }
        Peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        return true;
    }
}
