using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using ItemCounts = Il2CppSystem.Collections.Generic.Dictionary<int, int>;

namespace Multiplayer.Adapters;

/// <summary>
/// Gives each player their own once a day uses (see <see cref="DailyUses"/>). The game counts them for the whole world,
/// so after one player used the book or took their medicine, the others had to wait until tomorrow.
/// On the host, a use by a friend's character goes in that friend's count. On a friend's copy, the buttons and checks
/// read the friend's own count, which came with the save they joined with.
/// </summary>
internal static class DailyUseHooks
{
    private const string Consequence = "every player shares one use a day of books, games, showers and medicine";

    private static PatchKit? _hooks;

    /// <summary>The character whose next action the host is checking now, or 0 outside that check.</summary>
    private static long _checking;

    /// <summary>The item counts set aside while a friend's count is in their place, or null.</summary>
    private static ItemSwap? _swap;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(DailyUseHooks), typeof(ActionManager), "IsActionExecutable", new[] { typeof(AgentAction), typeof(long) },
            prefix: nameof(StartCheck), finalizer: nameof(EndCheck), done: "hooked ActionManager.IsActionExecutable for daily uses", consequence: Consequence);
        hooks.Patch(typeof(DailyUseHooks), typeof(FurnitureFuncGlobalUsage), "DailyKey", new[] { typeof(int) },
            postfix: nameof(KeyForPlayer), done: "hooked FurnitureFuncGlobalUsage.DailyKey", consequence: Consequence);
        hooks.Patch(typeof(DailyUseHooks), typeof(ItemManager), nameof(ItemManager.CheckQueuedItemUse), new[] { typeof(long), typeof(ItemData), typeof(string).MakeByRefType() },
            prefix: nameof(CheckingQueuedItem), finalizer: nameof(PutBackItems), done: "hooked ItemManager.CheckQueuedItemUse", consequence: Consequence);
        hooks.Patch(typeof(DailyUseHooks), typeof(ItemManager), "VerifyItemUse", new[] { typeof(long), typeof(int), typeof(string).MakeByRefType() },
            prefix: nameof(VerifyingItem), finalizer: nameof(PutBackItems), done: "hooked ItemManager.VerifyItemUse", consequence: Consequence);
        hooks.Patch(typeof(DailyUseHooks), typeof(ItemManager), nameof(ItemManager.UseItem), new[] { typeof(long), typeof(long), typeof(bool) },
            prefix: nameof(UsingItem), finalizer: nameof(CountItemUse), done: "hooked ItemManager.UseItem", consequence: Consequence);
    }

    // ---- Furniture ----

    private static void StartCheck(long __1, out long __state)
    {
        __state = _checking;
        _checking = __1;
    }

    private static void EndCheck(long __state) => _checking = __state;

    /// <summary>Counts a use under the player's own key when the limit is about the person using it.</summary>
    private static void KeyForPlayer(ref string __result)
    {
        try
        {
            if (__result != null && PlayerFor(_checking) is { } player) __result = DailyUses.KeyFor(__result, player);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("picking whose daily use this is", ex);
        }
    }

    // ---- Items ----

    private static void CheckingQueuedItem(ItemManager __instance, long __0, ItemData __1, out bool __state) =>
        __state = __1 != null && SwapIn(__instance, __0, __1.ItemConfigId);

    private static void VerifyingItem(ItemManager __instance, int __1, out bool __state) => __state = SwapIn(__instance, 0, __1);

    private static void UsingItem(ItemManager __instance, long __0, long __1, out bool __state) => __state = SwapIn(__instance, __0, 0, __1);

    private static void PutBackItems(ItemManager __instance, bool __state)
    {
        if (__state) SwapOut(__instance, keepCount: false);
    }

    private static void CountItemUse(ItemManager __instance, bool __state)
    {
        if (__state) SwapOut(__instance, keepCount: true);
    }

    /// <summary>
    /// Puts a friend's uses today of the item where the game counts item uses, so its check and count see only theirs.
    /// <paramref name="agent"/> is the character using it, or 0 for the player whose screens are running. The item is
    /// <paramref name="itemConfig"/>, or when that is 0, the one in the bag with id <paramref name="itemId"/>. Does
    /// nothing for the host, and gives whether it swapped.
    /// </summary>
    private static bool SwapIn(ItemManager items, long agent, int itemConfig, long itemId = 0)
    {
        try
        {
            if (_swap != null || PlayerFor(agent) is not { } player || Counters() is not { } counters) return false;

            var item = itemConfig != 0 ? itemConfig : items.GetItemData(itemId)?.ItemConfigId ?? 0;

            if (item == 0) return false;

            var own = new ItemCounts();

            if (counters.TryGetValue(DailyUses.ItemKey(item, player), out var used) && used > 0) own[item] = used;

            _swap = new ItemSwap(items._ItemDailyUsageDict_k__BackingField, player, item);
            items._ItemDailyUsageDict_k__BackingField = own;

            return true;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("reading a friend's item uses of the day", ex);

            return false;
        }
    }

    /// <summary>Gives the host their item counts back, first saving the friend's count under their own key when it may have changed.</summary>
    private static void SwapOut(ItemManager items, bool keepCount)
    {
        if (_swap is not { } swap) return;

        try
        {
            var own = items._ItemDailyUsageDict_k__BackingField;

            if (keepCount && own != null && own.TryGetValue(swap.Item, out var used) && Counters() is { } counters)
            {
                counters[DailyUses.ItemKey(swap.Item, swap.Player)] = used;
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail("saving a friend's item uses of the day", ex);
        }
        finally
        {
            items._ItemDailyUsageDict_k__BackingField = swap.HostCounts;
            _swap = null;
        }
    }

    /// <summary>The host's item counts, set aside while <see cref="Player"/>'s count of <see cref="Item"/> is in their place.</summary>
    private sealed record ItemSwap(ItemCounts? HostCounts, string Player, int Item);

    // ---- Players ----

    /// <summary>
    /// The friend whose use this is, or null for the host and for characters nobody plays. Give the character when the
    /// game names it, or 0 to take the player whose screens or turn the game is running now.
    /// </summary>
    private static string? PlayerFor(long agent)
    {
        if (FriendGame.PlayingAs is { } me) return agent == 0 || FriendGame.IsOwnCharacter(agent) ? me : null;

        if (agent == 0) agent = HostBus.ActingFor ?? (Bodies.IsMade(Bodies.Seat) ? Bodies.Seat : 0);

        return Bodies.IsMade(agent) ? DailyUses.NameOf(agent, Bodies.Names) : null;
    }

    /// <summary>The counters the game saves with the run, where it keeps the daily uses.</summary>
    private static Il2CppSystem.Collections.Generic.Dictionary<string, int>? Counters() =>
        GameSingleton.Existing<GameSaveManager>()?.GetGameSave()?.CurSave?.GameCounterDict;
}
