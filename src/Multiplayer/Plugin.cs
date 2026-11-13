using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace Multiplayer;

[BepInPlugin(Guid, "Multiplayer", Version)]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.dev.survivallog.multiplayer";
    private const string Version = "0.3.0";

    public override void Load()
    {
        Log.LogInfo($"===== Multiplayer {Version} started. This version can't connect to anyone yet.");
    }
}
