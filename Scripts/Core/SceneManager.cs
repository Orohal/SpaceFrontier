using Godot;
using SpaceFrontier.Networking;

namespace SpaceFrontier.Core;

public static class SceneManager
{
    public const string MainMenu = "res://Scenes/MainMenu/MainMenu.tscn";
    public const string SpaceScene = "res://Scenes/Game/SpaceScene.tscn";

    public static SceneTree? Tree => Engine.GetMainLoop() as SceneTree;

    public static Error Open(string path) =>
        Tree?.ChangeSceneToFile(path) ?? Error.CantCreate;

    /// <summary>NetworkManager is registered as a Godot autoload so scene switches never drop the session.</summary>
    public static NetworkManager EnsureNetworkManager()
    {
        var existing = Tree?.Root.GetNodeOrNull<NetworkManager>("NetworkManager")
            ?? NetworkManager.Instance;
        if (existing is not null) return existing;
        throw new InvalidOperationException("NetworkManager-Autoload fehlt in project.godot.");
    }
}
