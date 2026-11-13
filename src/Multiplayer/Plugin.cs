using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace Multiplayer;

[BepInPlugin(Guid, "Multiplayer", Version)]
[BepInDependency(ToolkitGuid, ToolkitVersion)]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.dev.survivallog.multiplayer";
    private const string Version = "0.5.0";

    /// <summary>Exiled's Toolkit: the mod reaches the game's save manager through it.</summary>
    private const string ToolkitGuid = "com.dev.survivallog.exiledtoolkit";
    private const string ToolkitVersion = ">=0.21.0";

    public override void Load()
    {
        Log.LogInfo($"===== Multiplayer {Version} started. This version can't connect to anyone yet.");
    }
}
