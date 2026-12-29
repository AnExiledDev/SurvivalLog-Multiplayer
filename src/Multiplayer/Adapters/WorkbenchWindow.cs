using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate.ReduxUI;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>Keeps a craft that finished on one workbench out of the window of a player at another one.</summary>
internal static class WorkbenchWindow
{
    private const string Filtering = "keeping another workbench's result out of your window";

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(WorkbenchWindow), typeof(Reducer_Web_ToolTable), "RA_Result",
            new[] { typeof(Ac_ToolTable_Result), typeof(State_Web_ToolTable), typeof(State_Data_Furniture), typeof(State_Data_Item) },
            prefix: nameof(SkipOtherBench), done: "hooked Reducer_Web_ToolTable.RA_Result",
            consequence: "a craft another player finishes can get your workbench stuck");
    }

    private static bool SkipOtherBench(Ac_ToolTable_Result __0, State_Web_ToolTable __1, ref State_Web_ToolTable __result)
    {
        try
        {
            if (__0 == null || __1 == null) return true;
            if (WorkbenchNews.IsForWindow(__0._FurnitureId_k__BackingField, __1._CurrentFurnitureId_k__BackingField)) return true;

            __result = __1;

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail(Filtering, ex);

            return true;
        }
    }
}
