using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime;
using Multiplayer.Core;
using static Multiplayer.Adapters.Il2CppApi;

namespace Multiplayer.Adapters;

/// <summary>
/// The list of items the screens keep, which is apart from the game's items. A friend's screens list the host's items,
/// whose ids differ from the ids the same items got on the friend's copy, so the two lists can't be mixed.
/// </summary>
internal static unsafe class ScreenItems
{
    /// <summary>Empties the screens' list of items, or returns false when the screens aren't loaded.</summary>
    public static bool Clear()
    {
        if (GameSingleton.Existing<ReduxUISystem>()?.GetData<State_Data_Item>(Il2CppType.Of<State_Data_Item>()) is not { } state) return false;

        state.Cache?.Clear();
        state.OwnerCache?.Clear();

        return true;
    }

    /// <summary>
    /// Fills <paramref name="events"/> with the event the game raises when an item is added, once for each item in the
    /// game here. False when the items can't be read.
    /// </summary>
    public static bool Read(List<BusEvent> events)
    {
        events.Clear();

        var dtoClass = Il2CppClassPointerStore<ItemDataDto>.NativeClassPtr;

        if (Game.World?._ItemManager?.Cache is not { } items || dtoClass == IntPtr.Zero) return false;

        var dtoType = il2cpp_class_get_type(dtoClass);

        foreach (var pair in items)
        {
            if (pair.Value is { } item) events.Add(AddedEvent(item, dtoType));
        }

        return true;
    }

    /// <summary>
    /// Fills <paramref name="events"/> with the event the game raises when a bag gets its size, once for each bag the
    /// screens here know. False when the screens aren't loaded.
    /// </summary>
    public static bool ReadBagSizes(List<BusEvent> events)
    {
        events.Clear();

        if (GameSingleton.Existing<ReduxUISystem>()?.GetData<State_Data_Item>(Il2CppType.Of<State_Data_Item>())?.BagCache is not { } sizes) return false;

        foreach (var pair in sizes)
        {
            events.Add(new BusEvent(BusSide.Screen, BusKeys.SetItemBag, 0, new BusValue[] { new IntValue(pair.Key), new IntValue(pair.Value) }));
        }

        return true;
    }

    private static BusEvent AddedEvent(ItemData item, nint dtoType)
    {
        var dto = ItemDataExtensions.ToDto(item);
        var pointer = dto.Pointer;
        var budget = GameValues.MostValues;
        var value = GameValues.Read(dtoType, (byte*)&pointer, ref budget, null);

        // The wrapper keeps the game's copy alive while it's read.
        GC.KeepAlive(dto);

        return new BusEvent(BusSide.Screen, BusKeys.AddOrNotifyItem, 0, new[] { value });
    }
}
