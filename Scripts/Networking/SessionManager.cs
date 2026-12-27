using Godot;
using SpaceFrontier.Gameplay;

namespace SpaceFrontier.Networking;

/// <summary>Fixed-tick host simulation clock, autosave cadence and offline freeze handling.</summary>
public partial class SessionManager : Node
{
    private double _accumulator;
    private double _saveTimer;
    private const float AutosaveInterval = 30f;

    public override void _Process(double delta)
    {
        var net = GetParent<NetworkManager>();
        if (!net.InSession || !net.IsHost) return;

        _accumulator += delta;
        while (_accumulator >= SimulationWorld.FixedTickSeconds)
        {
            _accumulator -= SimulationWorld.FixedTickSeconds;
            net.World.Step(SimulationWorld.FixedTickSeconds, net.Replication.ConsumeCommands());
        }

        net.Replication.TickReplication(delta);

        _saveTimer += delta;
        if (_saveTimer >= AutosaveInterval)
        {
            _saveTimer = 0;
            net.Persistence.SaveNow("Autosave");
        }
    }
}
