using System;
using System.Collections.Generic;
using System.Linq;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Web;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// What the host took from a friend's bag. <see cref="FromBody"/> is the friend's character when the items came out of
/// it, so the session can tell the friend if they are playing; it is null for a kept bag, which notes the take itself.
/// </summary>
internal sealed record BagTake(IReadOnlyList<TakenItem> Taken, long? FromBody, string? Problem);

/// <summary>
/// The host's look into friends' bags: the friends, what each one carries, and the places an item can go, plus moving
/// items out. A friend whose character is in the world has a live bag; one who is only in the save has a kept bag.
/// </summary>
internal sealed class BagAccess
{
    // From ItemManager.QuickMoveFail, which the game keeps private.
    private const int TooHeavy = 1;
    private const int NoRoom = 2;

    private readonly Action<string> _log;
    private bool _hasLoggedIcons;

    public BagAccess(Action<string> log) => _log = log;

    public BagsPanel Panel(string? openName, IReadOnlyCollection<long> online)
    {
        var config = GameSingleton.Existing<ConfigManager>();
        var friends = BagFriends.List(Bodies.Names, online, KeptCharacters.KeptNames);
        var rows = new List<BagFriendRow>(friends.Count);
        OpenBag? open = null;

        LogIconsOnce();

        foreach (var friend in friends)
        {
            var items = Items(friend, config);

            rows.Add(new BagFriendRow(friend.Name, friend.State, items.Count));

            if (friend.Name == openName) open = new OpenBag(friend.Name, friend.State, items);
        }

        return new BagsPanel(rows, open, Targets(config));
    }

    /// <summary>Moves one item from <paramref name="name"/>'s bag to <paramref name="target"/>.</summary>
    public BagTake Take(string name, BagItem item, long target)
    {
        if (Game.World?._ItemManager is not { } items) return Missed(Text.T("Load a run first.", "请先载入一局游戏。"));

        return item switch
        {
            BagItem.Live live when Bodies.Named(name) is { } body => TakeLive(items, body, live.ItemId, target),
            BagItem.Kept kept when Bodies.Named(name) == null => TakeKept(items, name, kept.Index, target),
            _ => Missed(Gone),
        };
    }

    /// <summary>Moves everything in <paramref name="name"/>'s bag to <paramref name="target"/>, stopping at the first item that won't go.</summary>
    public BagTake TakeAll(string name, long target)
    {
        if (Game.World?._ItemManager is not { } items) return Missed(Text.T("Load a run first.", "请先载入一局游戏。"));

        var taken = new List<TakenItem>();
        var body = Bodies.Named(name);
        var keys = body is { } id
            ? LiveBag(items, id).Select(item => (BagItem)new BagItem.Live(item.InstanceId)).ToList()
            : KeptCharacters.KeptBag(name).Select(entry => (BagItem)new BagItem.Kept(entry.Index)).ToList();

        foreach (var key in keys)
        {
            var one = Take(name, key, target);

            taken.AddRange(one.Taken);

            if (one.Problem != null) return new BagTake(taken, body, one.Problem);
        }

        return new BagTake(taken, body, null);
    }

    // ---- Taking ----

    private static BagTake TakeLive(ItemManager items, long body, long itemId, long target)
    {
        if (items.GetItemData(itemId) is not { ItemCount: > 0 } item || item.OwnerId != body) return Missed(Gone, body);

        var config = item.ItemConfigId;
        var before = item.ItemCount;

        items.TryQuickMoveItem(itemId, body, target, true, false);

        return BagMove.OutOf(before, LeftIn(items, itemId, body)) switch
        {
            BagMove.All all => new BagTake(new[] { new TakenItem(config, all.Moved) }, body, null),
            BagMove.Part part => new BagTake(new[] { new TakenItem(config, part.Moved) }, body, Problem((int)items._lastQuickMoveFail)),
            BagMove.None => Missed(Problem((int)items._lastQuickMoveFail), body),
            var move => throw new InvalidOperationException($"no rule for {move.GetType().Name}"),
        };
    }

    private static BagTake TakeKept(ItemManager items, string name, int index, long target)
    {
        if (KeptCharacters.TakeKept(items, name, index, target) is not { } take) return Missed(Gone);

        // Only part fitting counts as a problem, so taking everything stops here.
        return take.Move switch
        {
            BagMove.All all => new BagTake(new[] { new TakenItem(take.Config, all.Moved) }, null, null),
            BagMove.Part part => new BagTake(new[] { new TakenItem(take.Config, part.Moved) }, null, Problem(NoRoom)),
            BagMove.None => Missed(Problem(NoRoom)),
            var move => throw new InvalidOperationException($"no rule for {move.GetType().Name}"),
        };
    }

    private static int LeftIn(ItemManager items, long itemId, long owner) =>
        items.GetItemData(itemId) is { ItemCount: > 0 } item && item.OwnerId == owner ? item.ItemCount : 0;

    private static string Problem(int fail) => fail switch
    {
        TooHeavy => Text.T("That's too heavy to carry.", "太重了，背不动。"),
        NoRoom => Text.T("There's no room for it there.", "那里放不下。"),
        _ => Text.T("That item can't go there.", "这件物品放不进去。"),
    };

    private static string Gone => Text.T("That item isn't in the bag any more.", "这件物品已经不在背包里了。");

    private static BagTake Missed(string problem, long? body = null) => new(Array.Empty<TakenItem>(), body, problem);

    // ---- Reading ----

    private IReadOnlyList<BagItemRow> Items(BagFriend friend, ConfigManager? config)
    {
        var rows = new List<BagItemRow>();

        if (friend.Body is { } body)
        {
            if (Game.World?._ItemManager is not { } items) return rows;

            foreach (var item in LiveBag(items, body)) rows.Add(Row(new BagItem.Live(item.InstanceId), item.ItemConfigId, item.ItemCount, config));
        }
        else
        {
            foreach (var (index, item, count) in KeptCharacters.KeptBag(friend.Name)) rows.Add(Row(new BagItem.Kept(index), item._ItemConfigId_k__BackingField, count, config));
        }

        return rows.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(row => row.Count).ToList();
    }

    private static List<ItemData> LiveBag(ItemManager items, long owner)
    {
        var found = new List<ItemData>();
        var list = items.GetItemDataList(owner);

        for (var i = 0; list != null && i < list.Count; i++)
        {
            if (list[i] is { ItemCount: > 0 } item) found.Add(item);
        }

        return found;
    }

    private static BagItemRow Row(BagItem key, int configId, int count, ConfigManager? config)
    {
        var row = config == null ? null : ItemRow(config, configId);
        var name = config == null ? null : GameNames.ItemName(config, row);
        var icon = WebIcons.Icons.Resolve(GameNames.NonEmpty(row?.WebIcon) ?? GameNames.NonEmpty(row?.Icon));

        return new BagItemRow(key, configId, name ?? $"#{configId}", count, icon);
    }

    private static Config_Item? ItemRow(ConfigManager config, int configId) =>
        config._Config_Item_Dict is { } table && table.TryGetValue(configId, out var row) ? row : null;

    /// <summary>The icon folder is read once for every mod, on a worker, and its note is logged here on the main thread.</summary>
    private void LogIconsOnce()
    {
        var scan = WebIcons.StartScan();

        if (_hasLoggedIcons || !scan.IsCompleted) return;

        _hasLoggedIcons = true;
        _log(scan.IsCompletedSuccessfully ? scan.Result.Note : "Couldn't load the item icons, so items show a box instead");
    }

    // ---- Where items go ----

    /// <summary>The host's character first, then each storage at home.</summary>
    private static IReadOnlyList<BagTarget> Targets(ConfigManager? config)
    {
        var targets = new List<BagTarget>();

        if (Game.World?._AgentManager is not { } agents) return targets;

        var me = Bodies.SavedPlayer != 0 ? Bodies.SavedPlayer : agents._LeadingRoleId_k__BackingField;

        if (me != 0) targets.Add(new BagTarget(me, Text.T("My bag", "我的背包"), IsMe: true));

        var homes = HomeStorages(agents);
        var counts = new Dictionary<string, int>();

        foreach (var furniture in homes)
        {
            var name = FurnitureName(config, furniture);

            counts[name] = counts.GetValueOrDefault(name) + 1;
            targets.Add(new BagTarget(furniture.InstanceId, counts[name] == 1 ? name : $"{name} {counts[name]}", IsMe: false));
        }

        return targets;
    }

    /// <summary>
    /// The boxes at home a player puts things in. Left out: what the game keeps out of the crafting pool, drone bays
    /// (their items leave on trips), the neighbor's basket (what is in it goes to her) and the box by the door.
    /// </summary>
    private static List<Furniture> HomeStorages(AgentManager agents)
    {
        var homes = new List<Furniture>();
        var found = agents.GetFurnituresWithBag(agents.GetHomeMapId(), true, true, false);
        var basket = NeighborRules.GetBasketFurnitureId();

        for (var i = 0; found != null && i < found.Count; i++)
        {
            if (found[i] is not { } furniture || ItemManager.IsExcludedFromCostPool(furniture.InstanceId)) continue;
            if (StrangerTradeActiveManager.IsDroneHub(furniture.AgentConfigId) || StrangerTradeActiveManager.TripOf(furniture) != null) continue;
            if (basket > 0 && furniture.AgentConfigId == basket) continue;
            if (VehicleConfig.IsBoxOwner(furniture.InstanceId)) continue;

            homes.Add(furniture);
        }

        return homes;
    }

    private static string FurnitureName(ConfigManager? config, Furniture furniture)
    {
        var key = config?._Config_Furniture_Dict is { } table && table.TryGetValue(furniture.AgentConfigId, out var row) ? row?.Name : null;
        var name = config == null ? null : GameNames.Translate(config, key) ?? GameNames.NonEmpty(key);

        return name ?? Text.T("Box", "箱子");
    }
}
