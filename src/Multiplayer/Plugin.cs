using BepInEx;
using BepInEx.Unity.IL2CPP;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using HarmonyLib;
using Multiplayer.Adapters;

namespace Multiplayer;

[BepInPlugin(Guid, "Multiplayer", Version)]
[BepInDependency(ToolkitGuid, ToolkitVersion)]
public sealed class Plugin : BasePlugin
{
    internal const string Guid = "com.dev.survivallog.multiplayer";
    private const string Version = "0.13.2";

    /// <summary>Exiled's Toolkit: menu buttons, messages, hooks, the log and live settings come from it.</summary>
    private const string ToolkitGuid = "com.dev.survivallog.exiledtoolkit";
    private const string ToolkitVersion = ">=0.51.0";

    public override void Load()
    {
        // Written at once, so the lines just before a crash are in the file.
        var log = new ModLog(Log, "multiplayer.log") { WritesAtOnce = true };

        log.Write($"===== Multiplayer {Version} started");
        WebCache.UseOwnFolderIfShared(log.Write);
        BepInEx.Logging.Logger.Listeners.Add(new GameMessages(log.WriteFileOnly));

        var hooks = new PatchKit(new Harmony(Guid), log.Write);

        Bodies.Apply(hooks, log.Write);
        KeptCharacters.Apply(hooks, log.Write);
        HostGame.Apply(hooks);
        BusTap.Apply(hooks);
        HostBus.Apply(hooks);
        BagWindows.Apply(hooks, log.Write);
        WorkbenchWindow.Apply(hooks);
        Packages.Apply(hooks);
        ShowRelay.Apply(hooks);
        FriendGame.Apply(hooks);
        Saves.Apply(hooks);
        SkinSwap.Apply(hooks, log.Write);
        DailyUseHooks.Apply(hooks);
        log.Write($"{ShowRelay.Hooked} of {ShowRelay.HookCount} animation hooks in; hosting {(HostGame.CanHost ? "can" : "can't")} start");

        var session = new Session(Settings.Bind(Config), Version, log.Write);

        session.AddButtons();
        session.WatchSettings();
        Ticker.Use(session, log.Write);
        AddComponent<Ticker>();
    }
}
