using System;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;

namespace Multiplayer.Adapters;

/// <summary>
/// Keeps a bag window from failing without a word. The screens open bags only when they know each bag's size, and the
/// game throws for a bag they don't know, so the window never shows. Each copy gives its screens the size of every bag
/// it makes, and the host sends its sizes when a friend's screens start, so this steps in only when one was missed.
/// It then gives the bag the size the game gave it when it was made, and says so in the log.
/// </summary>
internal static class BagWindows
{
    /// <summary>Lines about bags a session logs at most, so a bag that keeps failing can't fill the log.</summary>
    private const int MostLogged = 30;

    /// <summary>The page that shows the player's bag next to the one they opened. The game opens no bag while it's up.</summary>
    private const string BagPage = "Backpack";

    private const string Filling = "filling in a bag size the screens didn't have";

    private static PatchKit? _hooks;
    private static Action<string>? _log;
    private static int _logged;

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        hooks.Patch(typeof(BagWindows), typeof(Reducer_Data_Item), "RA_GetBagList", new[] { typeof(Ac_Item_GetBagList), typeof(State_Data_Item) },
            prefix: nameof(FillMissingSizes), done: "hooked Reducer_Data_Item.RA_GetBagList",
            consequence: "a bag the screens don't know the size of doesn't open, and the log doesn't say why");
    }

    /// <summary>Lets a new session log its own lines about bags, after an earlier one used them all up.</summary>
    public static void LogAgain() => _logged = 0;

    /// <summary>
    /// Gives the screens the size of each bag being opened that they don't know. A bag with no size anywhere isn't
    /// opened, since the game would throw: the screens stay as they were.
    /// </summary>
    private static bool FillMissingSizes(Ac_Item_GetBagList __0, State_Data_Item __1, ref State_Data_Item __result)
    {
        if (__0 == null || __1?.BagCache is not { } sizes) return true;

        try
        {
            var owner = __0._OwnerId_k__BackingField;
            var target = __0._TargetId_k__BackingField;

            if (!HasSize(sizes, owner) || !HasSize(sizes, target))
            {
                __result = __1;

                return false;
            }

            if (IsBagPageUp()) Log($"Bags {owner} and {target} don't open, since the bag window is already up");
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Filling, ex);
        }

        return true;
    }

    /// <summary>True when the screens know the bag's size, or now do. The game skips an owner of -1.</summary>
    private static bool HasSize(Il2CppSystem.Collections.Generic.Dictionary<long, int> sizes, long owner)
    {
        if (owner == -1 || sizes.ContainsKey(owner)) return true;

        if (SizeInRules(owner) is not { } size)
        {
            Log($"The screens don't know the size of bag {owner}, and nothing here has that bag, so it doesn't open");

            return false;
        }

        sizes[owner] = size;
        Log($"The screens didn't know the size of bag {owner}, so it got size {size}, the size the game gives that bag");

        return true;
    }

    /// <summary>
    /// The size the game gives a bag when it's made: a piece of furniture's from its table row, the cart's from its
    /// grade, and a character's or a robot's from its bag, which also has what made it bigger.
    /// </summary>
    private static int? SizeInRules(long owner)
    {
        if (Game.World?._AgentManager?.GetAgent(owner) is not { } agent) return null;

        var config = agent._AgentConfigId_k__BackingField;

        if (agent.TryCast<Furniture>() == null) return agent._bagComponent?.GetBagConfigId() is > 0 and var size ? size : null;
        if (VehicleConfig.IsTrunkCartConfigId(config)) return VehicleConfig.GetTrunkBagId(VehicleConfig.GetOwnedGrade());

        return GameSingleton.Existing<ConfigManager>()?._Config_Furniture_Dict is { } table && table.TryGetValue(config, out var row) && row.BagId > 0
            ? row.BagId
            : null;
    }

    private static bool IsBagPageUp() => GameSingleton.Existing<ReduxUISystem>()?.webUILayer?.IsPageActive(BagPage) == true;

    private static void Log(string line)
    {
        if (_logged >= MostLogged) return;

        _logged++;
        _log?.Invoke(_logged == MostLogged ? $"{line}. More lines about bags aren't logged" : line);
    }
}
