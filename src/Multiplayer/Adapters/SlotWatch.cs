using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using GameStrings = Il2CppSystem.Collections.Generic.List<string>;

namespace Multiplayer.Adapters;

/// <summary>
/// Buying defense squares in co-op. A friend picks squares on their own copy, so their Buy sends the picks to the host,
/// who buys them from the shared wallet. The squares the host's world opens go to every friend, since a friend's copy
/// only has the ones that were in the save it got.
/// </summary>
internal static class SlotWatch
{
    private const string Buying = "sending a friend's defense squares to the host";
    private const string Watching = "noticing defense squares opened while friends play";

    private static readonly List<string> Opened = new();
    private static PatchKit? _hooks;
    private static IntPtr _world;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(SlotWatch), typeof(TowerRingUnlockManager), nameof(TowerRingUnlockManager.OnPickBuy), Type.EmptyTypes,
            prefix: nameof(SendBuy), done: "hooked TowerRingUnlockManager.OnPickBuy", consequence: "a friend can't buy defense squares");
        hooks.Patch(typeof(SlotWatch), typeof(TagManager), nameof(TagManager.AddTags), new[] { typeof(GameStrings) },
            postfix: nameof(AddedTags), done: "hooked TagManager.AddTags",
            consequence: "defense squares bought while friends play stay locked on their copies");
    }

    /// <summary>Starts noticing squares opened in the run loaded now. Only the host calls it.</summary>
    public static void Start()
    {
        _world = Game.WorldPointer;
        Opened.Clear();
    }

    public static void Stop()
    {
        _world = IntPtr.Zero;
        Opened.Clear();
    }

    /// <summary>Sends the squares opened since the last frame to every friend. Call it once a frame.</summary>
    public static void Frame(HostSession session)
    {
        if (Opened.Count == 0) return;

        if (session.Friends.Count > 0) session.WorldChanged(new TagsAdded(Opened.ToArray()));

        Opened.Clear();
    }

    /// <summary>
    /// Buys the squares a friend picked, on the host. The host's own picks are put back afterwards, less any the friend
    /// just bought. The wallet and the message about the buy are the friend's, since this runs as the friend.
    /// </summary>
    public static void Buy(IReadOnlyList<string> nodes)
    {
        if (Game.World?._TowerRingUnlockManager is not { _picked: { } picked } slots) throw new InvalidOperationException("the world isn't loaded");

        var hostPicks = Read(picked);

        Fill(picked, nodes);
        slots.OnPickBuy();

        var wasBought = picked.Count == 0;

        Fill(picked, wasBought ? hostPicks.FindAll(node => !Contains(nodes, node)) : hostPicks);
        slots.RevalidatePicked();
    }

    /// <summary>On a friend's copy the picks go to the host and are dropped here. On the host the buy runs as normal.</summary>
    private static bool SendBuy(TowerRingUnlockManager __instance)
    {
        try
        {
            if (__instance._picked is not { } picked || !FriendGame.SendSlotBuy(Read(picked))) return true;

            __instance.ClearPicked();

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Buying, ex);

            return false;
        }
    }

    private static void AddedTags(GameStrings? __0)
    {
        if (__0 == null || _world == IntPtr.Zero || Game.WorldPointer != _world) return;

        try
        {
            foreach (var tag in Read(__0))
            {
                if (TagsAdded.IsDefenseTag(tag)) Opened.Add(tag);
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Watching, ex);
        }
    }

    /// <summary>Opens on a friend's copy the squares the host's world opened.</summary>
    public static void Open(IReadOnlyList<string> tags)
    {
        if (Game.World?._TagManager is not { } tagManager) throw new InvalidOperationException("the world isn't loaded");

        var list = new GameStrings();

        foreach (var tag in tags) list.Add(tag);

        tagManager.AddTags(list);
    }

    private static List<string> Read(GameStrings list)
    {
        var read = new List<string>(list.Count);

        for (var i = 0; i < list.Count; i++) read.Add(list[i]);

        return read;
    }

    private static void Fill(GameStrings list, IEnumerable<string> nodes)
    {
        list.Clear();

        foreach (var node in nodes) list.Add(node);
    }

    private static bool Contains(IReadOnlyList<string> nodes, string node)
    {
        foreach (var each in nodes)
        {
            if (each == node) return true;
        }

        return false;
    }
}
