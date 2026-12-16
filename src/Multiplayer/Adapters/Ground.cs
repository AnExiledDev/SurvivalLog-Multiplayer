using System;
using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Multiplayer.Core;
using UnityEngine;
using DropIds = Il2CppSystem.Collections.Generic.List<long>;
using FreshIds = Il2CppSystem.Collections.Generic.HashSet<long>;

namespace Multiplayer.Adapters;

/// <summary>Reads and changes the items lying on the ground in the loaded world, for the host and its friends alike.</summary>
internal static class Ground
{
    /// <summary>Every item on the ground, without its saved copy, which only the items that changed need.</summary>
    public static List<GroundItem> Read(DropItemManager drops)
    {
        var lying = new List<GroundItem>();
        var fresh = drops._groundLootIds;

        if (drops._dropItems is not { } all) return lying;

        for (var i = 0; i < all.Count; i++)
        {
            if (Of(all[i], fresh) is { } item) lying.Add(item);
        }

        return lying;
    }

    /// <summary>Like <see cref="Read"/>, for just the items in <paramref name="drops"/> that are still on the ground.</summary>
    public static List<GroundItem> Read(DropItemManager manager, IReadOnlyCollection<long> drops)
    {
        var lying = new List<GroundItem>(drops.Count);
        var fresh = manager._groundLootIds;

        foreach (var id in drops)
        {
            if (Of(manager.FindDropItem(id), fresh) is { } item) lying.Add(item);
        }

        return lying;
    }

    private static GroundItem? Of(DropItem? drop, FreshIds? fresh)
    {
        if (drop?.Item is not { } item) return null;

        var at = drop.Position;
        var id = drop.InstanceId;

        return new GroundItem(id, drop.MapConfigId, at.x, at.y, at.z, drop.RotationY, drop.IsWaveLoot,
            IsNewLoot: fresh != null && fresh.Contains(id), item.ItemConfigId, item.ItemCount, Array.Empty<byte>());
    }

    /// <summary>The items with their saved copies filled in, leaving out any that went from the ground meanwhile.</summary>
    public static List<GroundItem> WithSaves(DropItemManager drops, IReadOnlyList<GroundItem> items)
    {
        var saved = new List<GroundItem>(items.Count);

        foreach (var item in items)
        {
            if (drops.FindDropItem(item.Drop)?.Item is { } data) saved.Add(item with { Item = Save(data) });
        }

        return saved;
    }

    /// <summary>
    /// Puts the host's item down here and returns its id here. The game's spawn picks the starting time left, so the
    /// host's saved copy goes over it straight after, before the world's update can rot it.
    /// </summary>
    public static long Make(DropItemManager drops, GroundItem item)
    {
        var save = Load(item.Item);
        var id = drops.SpawnGroundLootCore(new Vector3(item.X, item.Y, item.Z), item.Turn, item.Config, item.Count,
            save?.StartTime ?? 0, save?.TimeLeft ?? 0, item.Map, item.IsWaveLoot);

        if (id == 0) throw new InvalidOperationException($"the game put no {item.Config} down");

        Update(drops, id, item, save);

        return id;
    }

    /// <summary>Sets the item here to the host's count, saved copy and whether it is loot put down since the run loaded.</summary>
    public static void Update(DropItemManager drops, long id, GroundItem item) => Update(drops, id, item, Load(item.Item));

    /// <summary>
    /// Takes the item here off the ground with its model. The game's only way to do that without putting it in a bag is
    /// the one for loot an attack wave left, so the item is marked as that first.
    /// </summary>
    public static void TakeAway(DropItemManager drops, long id)
    {
        if (drops.FindDropItem(id) is not { } drop) return;

        var ids = new DropIds();

        drop.IsWaveLoot = true;
        ids.Add(id);
        drops.RemoveWaveLoot(ids);
        drops._groundLootIds?.Remove(id);
    }

    private static void Update(DropItemManager drops, long id, GroundItem item, ItemSave? save)
    {
        if (drops.FindDropItem(id)?.Item is not { } data) throw new InvalidOperationException($"{id} isn't on the ground here");

        data.ItemCount = item.Count;

        if (save != null) CopyOnto(data, save);

        if (drops._groundLootIds is not { } fresh) return;

        if (item.IsNewLoot) fresh.Add(id);
        else fresh.Remove(id);
    }

    /// <summary>
    /// The item as the game saves it. Each field is copied as it is, so <see cref="CopyOnto"/> needs no conversions.
    /// </summary>
    private static byte[] Save(ItemData item)
    {
        var save = new ItemSave
        {
            ItemConfigId = item.ItemConfigId,
            ItemCount = item.ItemCount,
            StartTime = item.StartTime,
            TimeLeft = item.TimeLeft,
            UseTimes = item.UseTimes,
            MaxUseTimes = item.MaxUseTimes,
            TimeScale = item.TimeScale,
            OriginalTimeLeft = item.OriginalTimeLeft,
            InstanceVD = item.InstanceVD,
            InstanceEffectEnd = item.InstanceEffectEnd,
            InstanceBurnValue = item.InstanceBurnValue,
            InstanceWeight = item.InstanceWeight,
            Polluted = item.Polluted,
            IsMapPreset = item.IsMapPreset,
            NoPackage = item.NoPackage,
            AnimalState = item.AnimalState,
            Soaked = item.Soaked,
        };

        return MemoryPackToolsExpand.SerializeObject<ItemSave>(save)?.AsSpan().ToArray() ?? Array.Empty<byte>();
    }

    private static ItemSave? Load(byte[] bytes) =>
        bytes.Length == 0 ? null : MemoryPackToolsExpand.DeserializeObject<ItemSave>(new Il2CppStructArray<byte>(bytes));

    private static void CopyOnto(ItemData item, ItemSave save)
    {
        item.StartTime = save.StartTime;
        item.TimeLeft = save.TimeLeft;
        item.UseTimes = save.UseTimes;
        item.MaxUseTimes = save.MaxUseTimes;
        item.TimeScale = save.TimeScale;
        item.OriginalTimeLeft = save.OriginalTimeLeft;
        item.InstanceVD = save.InstanceVD;
        item.InstanceEffectEnd = save.InstanceEffectEnd;
        item.InstanceBurnValue = save.InstanceBurnValue;
        item.InstanceWeight = save.InstanceWeight;
        item.Polluted = save.Polluted;
        item.IsMapPreset = save.IsMapPreset;
        item.NoPackage = save.NoPackage;
        item.AnimalState = save.AnimalState;
        item.Soaked = save.Soaked;
    }
}
