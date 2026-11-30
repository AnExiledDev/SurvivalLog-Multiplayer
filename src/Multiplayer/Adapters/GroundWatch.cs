using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;
using Multiplayer.Core;
using UnityEngine;
using DropItemShowManager = GameCore.HotUpdate.Battle.Show.DropItemShowManager;

namespace Multiplayer.Adapters;

/// <summary>
/// Notices items put down, picked up or rotting on the host's ground while friends play, and sends what changed. The
/// game saves ground items without their ids and leaves out loot put down since the run loaded, so a friend who joins
/// gets the whole ground right after the save.
/// </summary>
internal static class GroundWatch
{
    private static readonly GroundDiff Diff = new();
    private static readonly Failures SendFailures = new(line => _log?.Invoke(line));
    private static readonly Failures ReadFailures = new(line => _log?.Invoke(line));
    private static Action<string>? _log;
    private static IntPtr _world;
    private static readonly TouchedDrops Touched = new();

    /// <summary>True once the diff holds the ground a friend got, so the changes after it are the ones every friend needs.</summary>
    private static bool _isFollowing;

    /// <summary>
    /// True after a send failed. The diff counts a frame's changes as sent before they go, so after a failure it can't
    /// say what friends have, and the next change sends the whole ground instead.
    /// </summary>
    private static bool _isResending;

    public static void Apply(PatchKit hooks)
    {
        hooks.Patch(typeof(GroundWatch), typeof(DropItemShowManager), nameof(DropItemShowManager.OnSpawnDropItem),
            new[] { typeof(long), typeof(Vector3), typeof(float), typeof(int), typeof(int), typeof(Vector3) },
            postfix: nameof(TouchedDrop), done: "hooked DropItemShowManager.OnSpawnDropItem", consequence: "items put down while friends play won't show on their copies");
        hooks.Patch(typeof(GroundWatch), typeof(DropItemShowManager), nameof(DropItemShowManager.OnCollectDropItem), new[] { typeof(long) },
            postfix: nameof(TouchedDrop), done: "hooked DropItemShowManager.OnCollectDropItem", consequence: "items picked up while friends play stay on their copies");
        hooks.Patch(typeof(GroundWatch), typeof(DropItemShowManager), nameof(DropItemShowManager.OnRotConvertDropItem),
            new[] { typeof(long), typeof(Vector3), typeof(float), typeof(int), typeof(int) },
            postfix: nameof(TouchedDrop), done: "hooked DropItemShowManager.OnRotConvertDropItem", consequence: "items that rot on the ground stay fresh on friends' copies");
        hooks.Patch(typeof(GroundWatch), typeof(DropItemShowManager), nameof(DropItemShowManager.OnRefreshDropItem),
            new[] { typeof(long), typeof(Vector3), typeof(float), typeof(int), typeof(int) },
            postfix: nameof(TouchedDrop), done: "hooked DropItemShowManager.OnRefreshDropItem", consequence: "items the game puts down again may be missing on friends' copies");
        hooks.Patch(typeof(GroundWatch), typeof(DropItemManager), nameof(DropItemManager.TryPickupItem),
            new[] { typeof(long), typeof(long), typeof(int).MakeByRefType(), typeof(bool) },
            postfix: nameof(TouchedDrop), done: "hooked DropItemManager.TryPickupItem", consequence: "a stack partly picked up keeps its old count on friends' copies");
        hooks.Patch(typeof(GroundWatch), typeof(ItemManager), nameof(ItemManager.TryAddGroundItemSplit),
            new[] { typeof(long), typeof(ItemData), typeof(long), typeof(int).MakeByRefType() },
            postfix: nameof(TouchedSomewhere), done: "hooked ItemManager.TryAddGroundItemSplit", consequence: "a stack partly picked up keeps its old count on friends' copies");
    }

    /// <summary>Starts noticing changes in the run loaded now.</summary>
    public static void Start(Action<string> log)
    {
        _log = log;
        _world = Game.WorldPointer;
        SendFailures.Reset();
        ReadFailures.Reset();
        Forget();
    }

    public static void Stop()
    {
        _world = IntPtr.Zero;
        _log = null;
        Forget();
    }

    /// <summary>Sends what changed on the ground this frame. Friends still getting the save get it once theirs is in.</summary>
    public static void Frame(HostSession session)
    {
        if (session.Friends.Count == 0)
        {
            Forget();
            return;
        }

        if (!Touched.IsAny || !_isFollowing) return;

        try
        {
            if (Game.World?._DropItemManager is not { } drops) return;

            if (_isResending)
            {
                Resend(session, drops);
                return;
            }

            foreach (var changes in ChangesSinceLastLook(drops)) session.WorldChanged(changes with { Lying = Ground.WithSaves(drops, changes.Lying) });
        }
        catch (Exception ex)
        {
            _isResending = true;
            SendFailures.Note("send the items on the ground to friends", ex);
        }
        finally
        {
            Touched.Clear();
        }
    }

    /// <summary>
    /// The whole ground for a friend who just joined. The first friend starts the diff from it, so every change from
    /// here on reaches every friend. Nothing when it can't be read, and the friend's copy keeps the ground the save had.
    /// </summary>
    public static IReadOnlyList<Message> NotInSave()
    {
        try
        {
            if (!IsWatching || Game.World?._DropItemManager is not { } drops) return Array.Empty<Message>();

            var lying = Ground.Read(drops);

            if (!_isFollowing)
            {
                Diff.Clear();
                Diff.Since(lying);
                _isFollowing = true;
            }

            return GroundDiff.All(Ground.WithSaves(drops, lying));
        }
        catch (Exception ex)
        {
            ReadFailures.Note("read the items on the ground for a friend who joined", ex);

            return Array.Empty<Message>();
        }
    }

    /// <summary>Reads only the items the game's calls touched, unless one of them could not say which.</summary>
    private static List<GroundItems> ChangesSinceLastLook(DropItemManager drops)
    {
        if (Touched.IsEverything) return Diff.Since(Ground.Read(drops));

        return Diff.SinceNamed(Touched.Named, Ground.Read(drops, Touched.Named));
    }

    private static void Resend(HostSession session, DropItemManager drops)
    {
        var lying = Ground.Read(drops);

        _isResending = false;
        Diff.Clear();
        Diff.Since(lying);

        foreach (var all in GroundDiff.All(Ground.WithSaves(drops, lying))) session.WorldChanged(all);
    }

    private static bool IsWatching => _world != IntPtr.Zero && Game.WorldPointer == _world;

    /// <summary>For the game's calls whose first value is the id of the ground item they changed.</summary>
    private static void TouchedDrop(long __0)
    {
        if (IsWatching) Touched.Touched(__0);
    }

    /// <summary>
    /// For splitting a stack on the ground, whose first value is the item's owner. That is likely the ground item, but
    /// nothing here proves it, so the whole ground gets read.
    /// </summary>
    private static void TouchedSomewhere()
    {
        if (IsWatching) Touched.TouchedSomewhere();
    }

    private static void Forget()
    {
        Diff.Clear();
        Touched.Clear();
        _isFollowing = false;
        _isResending = false;
    }
}
