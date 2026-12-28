using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Checks the screen key lists in BusKeys against the game build. A key a screen raises that the list misses runs only
/// on the friend's copy, where the world is off, so the friend's click does nothing on the host. The game's event
/// numbers come from HotUpdate.dll in game-ref; who raises and who listens comes from the decomp in re/ida, which has to
/// be built from the same GameAssembly.dll as game-ref.
/// </summary>
[Trait("Category", "GameBuild")]
public class ScreenKeysGameBuildTests
{
    /// <summary>
    /// Keys the list sends that the decomp doesn't show a screen raising. The world view raises the dye target when the
    /// player picks one and an aim's click and cancel, and the hotkey manager raises the Tab pick up list. Leaving a trip is
    /// raised by the exit dialog's OK, whose code the game shares with another method, so the decomp shows only that one.
    /// </summary>
    private static readonly int[] AddedByHand =
    {
        BusKeys.DyeTargetSelected, BusKeys.CtrlPickup, BusKeys.AimPointSelected, BusKeys.AimCancel,
        BusKeys.ExploreExitConfirmed,
    };

    /// <summary>The calls that stay on the friend's copy, by their game names, so a key the game moves or renames fails here.</summary>
    private static readonly Dictionary<int, string> KeptHere = new()
    {
        [1039] = "EnumNotify_Furniture.SetPendingInstallBag",
        [1040] = "EnumNotify_Furniture.SetPendingMoveFurniture",
        [1214] = "EnumNotify_Furniture.BatchLayoutBegin",
        [1215] = "EnumNotify_Furniture.BatchLayoutCancel",
        [1216] = "EnumNotify_Furniture.BatchLayoutQuery",
        [1217] = "EnumNotify_Furniture.BatchLayoutConfirm",
        [1221] = "EnumNotify_Furniture.BatchLayoutUndo",
        [1225] = "EnumNotify_Furniture.BatchLayoutPlanSummary",
        [1251] = "EnumNotify_Furniture.InstallHoverReplaceQuery",
        [1341] = "EnumNotify_Furniture.TowerTurnToggle",
        [6000] = "EnumNotify_Action.AddLeadingRoleAction",
        [6006] = "EnumNotify_Action.ClearLeadingRoleAction",
        [6007] = "EnumNotify_Action.DoLeadingRoleActionCache",
        [6008] = "EnumNotify_Action.EnterPlanMode",
        [6009] = "EnumNotify_Action.ExitPlanMode",
        [6020] = "EnumNotify_Action.SwitchPlanType",
        [6029] = "EnumNotify_Action.EnqueueItemUse",
        [10001] = "EnumNotify_GameTime.ChangeGameSpeed",
        [10016] = "EnumNotify_GameTime.DaySettlementCommitted",
        [13004] = "EnumNotify_MapJump.FloorMoveRequest",
        [13008] = "EnumNotify_MapJump.MapJumpRequest",
        [13011] = "EnumNotify_MapJump.SwitchFloor",
        [19003] = "EnumNotify_Lifecycle.PauseBattleLogic",
        [19004] = "EnumNotify_Lifecycle.RequestInitialState",
        [19005] = "EnumNotify_Lifecycle.ResumeBattleLogic",
        [19011] = "EnumNotify_Lifecycle.UserUIPauseHoldBegin",
        [19012] = "EnumNotify_Lifecycle.UserUIPauseHoldEnd",
        [35021] = "EnumNotify_TowerDefense.TowerSlotPickBuy",
        [35024] = "EnumNotify_TowerDefense.TowerSlotPickClear",
        [35060] = "EnumNotify_TowerDefense.QueryTowerSlotPick",
        [35062] = "EnumNotify_TowerDefense.RequestRepairAll",
        [43002] = "EnumNotify_Renovation.EnterFromItem",
        [43025] = "EnumNotify_Renovation.EnterFromDyeItem",
    };

    /// <summary>The calls whose callback the host answers over the connection, by their game names.</summary>
    private static readonly Dictionary<int, string> AnsweredByHost = new()
    {
        [24013] = "EnumNotify_HandMade.HandMade_BatchCollect",
        [24014] = "EnumNotify_HandMade.HandMade_BatchDropRemaining",
        [24015] = "EnumNotify_HandMade.HandMade_UnpackPackages",
        [43019] = "EnumNotify_Renovation.DyeTargetSelected",
    };

    // An argument may start with a cast, like (int64_t)id. Builds of the decomp differ in which casts they print.
    private static readonly Regex RaisedForAll = new(@"EventDispatcherTools::NotifyGlobal(?:<[^(]*>)?\(\s*((?:\([^()]*\))?[^,)]+)", RegexOptions.Compiled);
    private static readonly Regex RaisedForOne = new(@"EventDispatcherTools::NotifyInstance(?:<[^(]*>)?\(\s*(?:\([^()]*\))?[^,)]+,\s*((?:\([^()]*\))?[^,)]+)", RegexOptions.Compiled);
    private static readonly Regex Listened = new(@"EventDispatcher::RegisterNotify_(?:Global|Instance)(?:<[^(]*>)?\(\s*[^,]+,\s*[^,]+,\s*([^,]+)", RegexOptions.Compiled);
    private static readonly Regex NamedKey = new(@"EnumNotify_[A-Za-z0-9]+__Enum_[A-Za-z0-9_]+", RegexOptions.Compiled);
    private static readonly Regex NumberedKey = new(@"__Enum\)(0x[0-9A-Fa-f]+|[0-9]+)", RegexOptions.Compiled);
    private static readonly Regex DecompMd5 = new(@"md5 `([0-9a-f]{32})`", RegexOptions.Compiled);

    [Fact]
    public void Every_key_a_screen_raises_for_the_games_logic_is_sent_to_the_host()
    {
        var game = ScreenKeysInTheGame().Concat(AddedByHand).ToHashSet();
        var listed = BusKeys.ScreenKeys.ToHashSet();
        var missing = string.Join(",", game.Except(listed).Order());
        var gone = string.Join(",", listed.Except(game).Order());

        Assert.True(missing == "" && gone == "", $"not on the list: {missing}; on the list but no screen raises it now: {gone}");
    }

    [Fact]
    public void Every_listed_screen_key_is_an_event_in_the_game()
    {
        var events = GameEvents();

        Assert.Empty(BusKeys.ScreenKeys.Where(key => !events.ContainsValue(key)).Order());
    }

    [Fact]
    public void The_calls_kept_on_the_friends_copy_are_the_same_events_in_the_game()
    {
        AssertSameEvents(KeptHere, BusKeys.IsKeptHere);
    }

    [Fact]
    public void The_calls_the_host_answers_are_the_same_events_in_the_game()
    {
        AssertSameEvents(AnsweredByHost, BusKeys.IsAnsweredByHost);
    }

    /// <summary>These are used by number and no list above pins them by name.</summary>
    [Theory]
    [InlineData("EnumNotify_TowerDefense__Enum_MolotovAimStateChanged", BusKeys.AimStateChanged)]
    [InlineData("EnumNotify_TowerDefense__Enum_MolotovPointSelected", BusKeys.AimPointSelected)]
    [InlineData("EnumNotify_TowerDefense__Enum_MolotovAimCancel", BusKeys.AimCancel)]
    [InlineData("EnumNotify_Power__Enum_FuelGeneratorFuelAddBatch", BusKeys.FuelGeneratorFuelAddBatch)]
    [InlineData("EnumNotify_Power__Enum_HeaterFuelAddBatch", BusKeys.HeaterFuelAddBatch)]
    public void The_aim_and_batch_fuel_keys_are_the_same_events_in_the_game(string name, int key)
    {
        Assert.Equal(key, GameEvents()[name]);
    }

    /// <summary>
    /// The screen keys <paramref name="isOnList"/> takes are exactly <paramref name="pinned"/>, and each pinned key is still
    /// the game event of that name.
    /// </summary>
    private static void AssertSameEvents(Dictionary<int, string> pinned, Func<int, bool> isOnList)
    {
        var events = GameEvents();
        var named = pinned.ToDictionary(pair => pair.Key, pair => events.TryGetValue(pair.Value.Replace(".", "__Enum_"), out var key) ? key : -1);

        Assert.Equal(pinned.Keys.Order(), named.Values.Order());
        Assert.Equal(pinned.Keys.Order(), BusKeys.ScreenKeys.Where(isOnList).Order());
    }

    /// <summary>Every key a screen class raises that a logic class listens to, read from the decomp.</summary>
    private static HashSet<int> ScreenKeysInTheGame()
    {
        var decomp = DecompFor(Above("game-ref", "GameAssembly.dll"));
        var events = GameEvents();
        var raised = Keys(ClassFiles(decomp, "GameCore.HotUpdate.ReduxUI."), events, RaisedForAll, RaisedForOne);
        var listened = Keys(ClassFiles(decomp, "GameCore.HotUpdate.Battle.Logic."), events, Listened);

        raised.UnionWith(NamedKeysWhereRaised(ClassFiles(decomp, "GameCore.HotUpdate.ReduxUI."), events));
        raised.IntersectWith(listened);

        return raised;
    }

    private static HashSet<int> Keys(IEnumerable<string> files, Dictionary<string, int> events, params Regex[] calls)
    {
        var keys = new HashSet<int>();

        foreach (var file in files)
        {
            var code = File.ReadAllText(file);

            if (!code.Contains("Notify", StringComparison.Ordinal)) continue;

            foreach (var call in calls)
            {
                foreach (Match match in call.Matches(code))
                {
                    if (KeyOf(match.Groups[1].Value, events) is { } key) keys.Add(key);
                }
            }
        }

        return keys;
    }

    /// <summary>
    /// Every key named in a method that raises one. A screen that picks between two keys puts the pick in a variable
    /// first, so the call itself doesn't name it.
    /// </summary>
    private static HashSet<int> NamedKeysWhereRaised(IEnumerable<string> files, Dictionary<string, int> events)
    {
        var keys = new HashSet<int>();

        foreach (var file in files)
        {
            var code = File.ReadAllText(file);

            if (!code.Contains("EventDispatcherTools::Notify", StringComparison.Ordinal)) continue;

            foreach (Match match in NamedKey.Matches(code))
            {
                if (events.TryGetValue(match.Value, out var key)) keys.Add(key);
            }
        }

        return keys;
    }

    /// <summary>The key a call passes, by its name or as a number cast to the enum, or null for a key in a variable.</summary>
    private static int? KeyOf(string argument, Dictionary<string, int> events)
    {
        var named = NamedKey.Match(argument);

        if (named.Success) return events.TryGetValue(named.Value, out var key) ? key : null;

        var numbered = NumberedKey.Match(argument);

        if (!numbered.Success) return null;

        var digits = numbered.Groups[1].Value;

        return digits.StartsWith("0x", StringComparison.Ordinal)
            ? int.Parse(digits[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : int.Parse(digits, CultureInfo.InvariantCulture);
    }

    /// <summary>Every file of every class whose name starts with <paramref name="prefix"/>.</summary>
    private static IEnumerable<string> ClassFiles(string decomp, string prefix) =>
        Directory.EnumerateDirectories(decomp)
            .Where(dir => Path.GetFileName(dir).StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories));

    /// <summary>
    /// The decomp's game classes, after checking it was built from <paramref name="gameAssembly"/>. A decomp a build behind
    /// would check the lists against the old game and pass.
    /// </summary>
    private static string DecompFor(string gameAssembly)
    {
        var ida = Above("re", "ida");
        var readme = File.ReadAllText(Path.Combine(ida, "README-agents.md"));
        var built = DecompMd5.Match(readme).Groups[1].Value;

        using var file = File.OpenRead(gameAssembly);
        var actual = Convert.ToHexString(MD5.HashData(file)).ToLowerInvariant();

        Assert.True(built == actual, $"re/ida was built from GameAssembly.dll {built}, game-ref has {actual}; rebuild the decomp (re/ida-pipeline/README.md)");

        return Path.Combine(ida, "agent", "game", "GameCore");
    }

    /// <summary>Every game event in HotUpdate.dll, as the decomp names it (EnumNotify_Wish__Enum_Name), with its number.</summary>
    private static Dictionary<string, int> GameEvents()
    {
        using var file = File.OpenRead(Above("game-ref", "BepInEx", "interop", "HotUpdate.dll"));
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var events = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            var typeName = reader.GetString(type.Name);

            if (!typeName.StartsWith("EnumNotify_", StringComparison.Ordinal)) continue;

            foreach (var fieldHandle in type.GetFields())
            {
                var field = reader.GetFieldDefinition(fieldHandle);

                if ((field.Attributes & FieldAttributes.Literal) == 0) continue;

                var value = reader.GetConstant(field.GetDefaultValue());
                var blob = reader.GetBlobReader(value.Value);

                events[$"{typeName}__Enum_{reader.GetString(field.Name)}"] = value.TypeCode switch
                {
                    ConstantTypeCode.Int32 => blob.ReadInt32(),
                    ConstantTypeCode.UInt32 => (int)blob.ReadUInt32(),
                    ConstantTypeCode.Int16 => blob.ReadInt16(),
                    ConstantTypeCode.UInt16 => blob.ReadUInt16(),
                    _ => throw new InvalidDataException($"{typeName}.{reader.GetString(field.Name)} is a {value.TypeCode}"),
                };
            }
        }

        Assert.NotEmpty(events);

        return events;
    }

    internal static string Above(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());

            if (File.Exists(path) || Directory.Exists(path)) return path;
        }

        throw new FileNotFoundException($"no {Path.Combine(parts)} above the tests");
    }
}
