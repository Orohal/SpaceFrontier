using Godot;
using SpaceFrontier.Gameplay;

namespace SpaceFrontier.Networking;

/// <summary>Creates the player-hosted or dedicated authoritative ENet server.</summary>
public partial class HostManager : Node
{
    public ENetMultiplayerPeer? Peer { get; private set; }

    public bool Start(int port, string hostName, bool loadSavedWorld) => StartInternal(port, loadSavedWorld, dedicated: false);
    public bool StartDedicated(int port, bool loadSavedWorld) => StartInternal(port, loadSavedWorld, dedicated: true);

    private bool StartInternal(int port, bool loadSavedWorld, bool dedicated)
    {
        var peer = new ENetMultiplayerPeer();
        // Max clients = 10 slots. In player-host mode the host occupies one slot locally.
        int maxClients = dedicated ? SimulationWorld.MaxPlayers : SimulationWorld.MaxPlayers - 1;
        Error err = peer.CreateServer(port, maxClients, 2, 0, 0);
        if (err != Error.Ok)
        {
            peer.Dispose();
            GD.PrintErr($"ENet CreateServer fehlgeschlagen: {err}");
            return false;
        }
        Peer = peer;
        Multiplayer.MultiplayerPeer = peer;

        var net = GetParent<NetworkManager>();
        bool loaded = loadSavedWorld && net.Persistence.TryLoadAndRestore(net.World);
        if (!loaded)
        {
            net.World.SpawnInitialAi(2);
            if (!dedicated)
                net.World.TryStartMission(net.World.HostPlayerId, "first_contact", "boot_first_contact", out _);
            net.Persistence.SaveNow("Welt initialisiert");
        }
        GD.Print($"{(dedicated ? "Dedicated Server" : "Host")} gestartet auf UDP {port}, Welt geladen: {loaded}");
        return true;
    }
}
