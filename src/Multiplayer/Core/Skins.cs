using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// One look a player can pick for their character: a row of the game's player table, the setting value that picks it,
/// the model the game shows for that row, and its name in English and Chinese.
/// </summary>
public sealed record Skin(int Row, string Key, string Model, string English, string Chinese);

/// <summary>The looks players can pick, and which look each character in this PC's world gets.</summary>
public static class Skins
{
    /// <summary>The character keeps the look it has.</summary>
    public const int Normal = 0;

    /// <summary>The setting value that opens the Skin tab the first time the player joins a friend.</summary>
    public const string AskKey = "Ask";

    /// <summary>The setting value that keeps the look the character has.</summary>
    public const string DefaultKey = "Default";

    /// <summary>
    /// The four player characters, then the people from town, named the way the game names them. Each is a row of
    /// Config_Player, and the model is that row's SpineName. Two rows the game calls "Customer" get names that tell them
    /// apart. The cat, the robots and the zombies are left out, since they don't walk like a person.
    /// </summary>
    public static IReadOnlyList<Skin> All { get; } = new[]
    {
        new Skin(1, "WageSlave", "Player/PF_WorkingBoy", "Wage Slave", "打工仔"),
        new Skin(1002, "Student", "Player/PF_NeighborGirl", "Student", "大学生"),
        new Skin(1003, "WarehouseManager", "Player/PF_WarehouseManager", "Warehouse Manager", "仓库管理员"),
        new Skin(1004, "Veteran", "Player/PF_Veteran", "Veteran", "退伍军人"),
        new Skin(26, "MiddleAgedCustomer", "Player/NPC1", "Middle-Aged Customer", "市场中年顾客"),
        new Skin(12, "Neighbor", "Player/NPC2", "Neighbor", "邻居中年男性"),
        new Skin(14, "SalesAssistant", "Player/NPC3", "Sales Assistant", "超市女售货员"),
        new Skin(15, "Cashier", "Player/NPC4", "Cashier", "超市女促销员"),
        new Skin(29, "HoardingMan", "Player/NPC5", "Hoarding Middle-Aged Man", "超市囤货中年男"),
        new Skin(17, "Repairman", "Player/NPC6", "Repairman", "装修男工人"),
        new Skin(18, "LittleGirl", "Player/NPC7", "Little Girl", "小女孩"),
        new Skin(19, "Schoolboy", "Player/NPC8", "Schoolboy", "背书包的学生"),
        new Skin(20, "YoungWoman", "Player/NPC9", "Young Woman", "年轻女顾客"),
        new Skin(21, "YoungMan", "Player/NPC10", "Young Man", "年轻男顾客"),
        new Skin(22, "PoliceOfficer", "Player/NPC11", "Police Officer", "警察"),
        new Skin(33, "ReturnsCounterGirl", "Player/NPC12", "Returns Counter Girl", "回收专柜女店员"),
    };

    /// <summary>Every value the setting takes: Default, Ask, then one per look.</summary>
    public static IReadOnlyList<string> SettingValues { get; } = MakeSettingValues();

    /// <summary>The look for a row, or null for <see cref="Normal"/> and for a row that isn't a look.</summary>
    public static Skin? Of(int row)
    {
        foreach (var skin in All)
        {
            if (skin.Row == row) return skin;
        }

        return null;
    }

    /// <summary>The row a setting value picks. Ask and anything unknown keep the character's look.</summary>
    public static int FromSetting(string value)
    {
        foreach (var skin in All)
        {
            if (string.Equals(skin.Key, value, StringComparison.OrdinalIgnoreCase)) return skin.Row;
        }

        return Normal;
    }

    /// <summary>The setting value for a row. A row that isn't a look gives <see cref="DefaultKey"/>.</summary>
    public static string SettingFor(int row) => Of(row)?.Key ?? DefaultKey;

    public static bool IsAsking(string value) => string.Equals(value, AskKey, StringComparison.OrdinalIgnoreCase);

    /// <summary>A row a friend sent, or <see cref="Normal"/> when it isn't one of the looks.</summary>
    public static int Checked(int row) => Of(row) is null ? Normal : row;

    /// <summary>
    /// The looks on the host's PC: the host's character and each friend's, by the ids in the roster, which are the
    /// ids the host uses. A character on <see cref="Normal"/> is left out.
    /// </summary>
    public static Dictionary<long, int> ForHost(IReadOnlyList<RosterEntry> roster)
    {
        var looks = new Dictionary<long, int>();

        foreach (var player in roster)
        {
            if (player.Body != 0 && player.Skin != Normal) looks[player.Body] = player.Skin;
        }

        return looks;
    }

    /// <summary>
    /// The looks on a friend's PC, by the ids this copy has for the host's characters. The friend's character takes
    /// <paramref name="mySkin"/>, the friend's setting, which is newer than what the roster says about them.
    /// </summary>
    /// <param name="myBody">This friend's character, by the host's id, or null before the host said which it is.</param>
    /// <param name="localOf">The id this copy has for a host id, or null when it has none yet.</param>
    public static Dictionary<long, int> ForFriend(IReadOnlyList<RosterEntry> roster, long? myBody, int mySkin, Func<long, long?> localOf)
    {
        var looks = new Dictionary<long, int>();

        foreach (var player in roster)
        {
            if (player.Body == 0 || player.Body == myBody || player.Skin == Normal || localOf(player.Body) is not { } here) continue;

            looks[here] = player.Skin;
        }

        if (myBody is { } body && mySkin != Normal && localOf(body) is { } mine) looks[mine] = mySkin;

        return looks;
    }

    private static string[] MakeSettingValues()
    {
        // Default comes first. BepInEx sets a saved value that isn't on the list to the first one, so a Normal saved
        // by 0.12.2 or earlier keeps the character's look and doesn't open the Skin tab again.
        var values = new string[All.Count + 2];
        values[0] = DefaultKey;
        values[1] = AskKey;

        for (var i = 0; i < All.Count; i++) values[i + 2] = All[i].Key;

        return values;
    }
}
