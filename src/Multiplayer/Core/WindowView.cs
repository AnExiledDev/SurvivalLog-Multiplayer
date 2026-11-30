using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Multiplayer.Core;

public enum WindowRole
{
    /// <summary>Neither hosting nor in someone's game.</summary>
    Alone,
    Hosting,

    /// <summary>Asking a host, or getting its save.</summary>
    Joining,

    /// <summary>Playing in a host's world.</summary>
    Joined,
}

/// <summary>This computer's address on the internet, which only a website can tell it.</summary>
public abstract record PublicAddress
{
    private PublicAddress() { }

    /// <summary>Not asked for, so a host sharing their screen doesn't show it by accident.</summary>
    public sealed record Hidden : PublicAddress;

    public sealed record Looking : PublicAddress;

    public sealed record Found(string Address) : PublicAddress;

    public sealed record Failed(string Why) : PublicAddress;
}

public sealed record HostPanel(
    bool CanHost,
    string? Why,
    int Port,
    IReadOnlyList<string> Lan,
    PublicAddress Public,
    string Password,
    bool HasSteam,
    int Friends,
    int MostFriends)
{
    /// <summary>What the Host tab shows when reading it failed.</summary>
    public static HostPanel Empty { get; } = new(false, null, 0, Array.Empty<string>(), new PublicAddress.Hidden(), "", false, 0, 0);
}

public sealed record SteamHostRow(ulong Id, string Name, string? Avatar, bool IsSameVersion, string Version);

/// <summary>Where a join is at. <paramref name="Part"/> is how much of the save has arrived, from 0 to 1.</summary>
public sealed record JoinProgress(JoinStep Step, float Part, string Host);

public enum JoinStep
{
    Asking,
    Receiving,
    Loading,

    /// <summary>The host moved to a new world or the link dropped, and the friend is joining again on their own.</summary>
    Rejoining,
}

public sealed record JoinPanel(
    string Address,
    string Name,
    IReadOnlyList<RecentHost> Recent,
    bool HasSteam,
    IReadOnlyList<SteamHostRow> SteamHosts,
    JoinProgress? Progress,
    string? Error)
{
    /// <summary>What the Join tab shows when reading it failed.</summary>
    public static JoinPanel Empty { get; } = new("", "", Array.Empty<RecentHost>(), false, Array.Empty<SteamHostRow>(), null, null);
}

public enum PlayerState
{
    Joining,
    Playing,
}

public sealed record PlayerRow(
    ulong Id,
    string Name,
    bool IsHost,
    bool IsMe,
    int? PingMs,
    string Where,
    PlayerState State,
    float Part,
    string? Avatar,
    ModDiff? Mods);

public enum BagFriendState
{
    /// <summary>Playing now.</summary>
    Online,

    /// <summary>Left, with their character still in the world.</summary>
    Away,

    /// <summary>Not in the world since the host loaded it: only in the file next to the save.</summary>
    Saved,
}

public sealed record BagFriendRow(string Name, BagFriendState State, int Items);

public sealed record BagItemRow(BagItem Item, int Config, string Name, int Count, string? Icon);

public sealed record OpenBag(string Name, BagFriendState State, IReadOnlyList<BagItemRow> Items);

/// <summary>Where a taken item can go: the host's character or one of the boxes at home.</summary>
public sealed record BagTarget(long Owner, string Name, bool IsMe);

public sealed record BagsPanel(IReadOnlyList<BagFriendRow> Friends, OpenBag? Open, IReadOnlyList<BagTarget> Targets);

/// <summary>One look on the Skin tab: its row and its name in the player's language.</summary>
public sealed record SkinOption(int Row, string Name);

/// <summary>
/// The Skin tab: the look the player picked (<see cref="Skins.Normal"/> to keep their character's look), true while the
/// setting still says to ask, and every look they can pick.
/// </summary>
public sealed record SkinPanel(int Chosen, bool IsAsking, IReadOnlyList<SkinOption> Options)
{
    /// <summary>What the Skin tab shows when reading it failed.</summary>
    public static SkinPanel Empty { get; } = new(Skins.Normal, false, Array.Empty<SkinOption>());

    public static SkinPanel For(string setting, bool isChinese)
    {
        var options = new List<SkinOption>(Skins.All.Count);

        foreach (var skin in Skins.All) options.Add(new SkinOption(skin.Row, isChinese ? skin.Chinese : skin.English));

        return new SkinPanel(Skins.FromSetting(setting), Skins.IsAsking(setting), options);
    }
}

/// <summary>Everything the Multiplayer window draws. <see cref="Bags"/> is there only for a host.</summary>
public sealed record WindowView(
    WindowTab Tab,
    WindowRole Role,
    bool IsChinese,
    string Hotkey,
    HostPanel Host,
    JoinPanel Join,
    IReadOnlyList<PlayerRow> Players,
    BagsPanel? Bags,
    SkinPanel Skin)
{
    /// <summary>
    /// What <paramref name="read"/> gives, or <paramref name="empty"/> when it throws. Each part of the view is read this
    /// way, so one that fails shows empty and the window still opens and updates: it is how the player stops hosting or
    /// leaves.
    /// </summary>
    public static T Part<T>(Failures failures, string doing, Func<T> read, T empty)
    {
        try
        {
            return read();
        }
        catch (Exception ex)
        {
            failures.Note(doing, ex);

            return empty;
        }
    }

    /// <summary>The view as the JSON the page's open and update calls take.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteString("tab", WindowCommand.TabName(Tab));
            json.WriteString("role", Name(Role));
            json.WriteString("lang", IsChinese ? "zh" : "en");
            json.WriteString("hotkey", Hotkey);
            WriteHost(json, Host);
            WriteJoin(json, Join);
            WritePlayers(json, Players);

            if (Bags is null) json.WriteNull("bags");
            else WriteBags(json, Bags);

            WriteSkin(json, Skin);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteHost(Utf8JsonWriter json, HostPanel host)
    {
        json.WriteStartObject("host");
        json.WriteBoolean("canHost", host.CanHost);
        WriteText(json, "why", host.Why);
        json.WriteNumber("port", host.Port);
        WriteList(json, "lan", host.Lan, json.WriteStringValue);
        WritePublic(json, host.Public);
        json.WriteString("password", host.Password);
        json.WriteBoolean("steam", host.HasSteam);
        json.WriteNumber("friends", host.Friends);
        json.WriteNumber("most", host.MostFriends);
        json.WriteEndObject();
    }

    private static void WritePublic(Utf8JsonWriter json, PublicAddress address)
    {
        json.WriteStartObject("public");

        switch (address)
        {
            case PublicAddress.Hidden:
                json.WriteString("state", "hidden");
                break;
            case PublicAddress.Looking:
                json.WriteString("state", "looking");
                break;
            case PublicAddress.Found found:
                json.WriteString("state", "found");
                json.WriteString("address", found.Address);
                break;
            case PublicAddress.Failed failed:
                json.WriteString("state", "failed");
                json.WriteString("why", failed.Why);
                break;
            default:
                throw new InvalidOperationException($"no state for {address.GetType().Name}");
        }

        json.WriteEndObject();
    }

    private static void WriteJoin(Utf8JsonWriter json, JoinPanel join)
    {
        json.WriteStartObject("join");
        json.WriteString("address", join.Address);
        json.WriteString("name", join.Name);
        WriteList(json, "recent", join.Recent, host => WriteRecent(json, host));
        json.WriteBoolean("steam", join.HasSteam);
        WriteList(json, "steamHosts", join.SteamHosts, host => WriteSteamHost(json, host));

        if (join.Progress is null)
        {
            json.WriteNull("progress");
        }
        else
        {
            json.WriteStartObject("progress");
            json.WriteString("step", join.Progress.Step.ToString().ToLowerInvariant());
            json.WriteNumber("part", Math.Clamp(join.Progress.Part, 0, 1));
            json.WriteString("host", join.Progress.Host);
            json.WriteEndObject();
        }

        WriteText(json, "error", join.Error);
        json.WriteEndObject();
    }

    private static void WriteRecent(Utf8JsonWriter json, RecentHost host)
    {
        json.WriteStartObject();
        json.WriteString("address", host.Address);
        json.WriteString("name", host.Name);

        if (host.SteamPlayer is { } player) json.WriteString("steamId", Id(player));
        else json.WriteNull("steamId");

        json.WriteEndObject();
    }

    private static void WriteSteamHost(Utf8JsonWriter json, SteamHostRow host)
    {
        json.WriteStartObject();
        json.WriteString("id", Id(host.Id));
        json.WriteString("name", host.Name);
        WriteText(json, "avatar", host.Avatar);
        json.WriteBoolean("sameVersion", host.IsSameVersion);
        json.WriteString("version", host.Version);
        json.WriteEndObject();
    }

    private static void WritePlayers(Utf8JsonWriter json, IReadOnlyList<PlayerRow> players) => WriteList(json, "players", players, player =>
    {
        json.WriteStartObject();
        json.WriteString("id", Id(player.Id));
        json.WriteString("name", player.Name);
        json.WriteBoolean("isHost", player.IsHost);
        json.WriteBoolean("isMe", player.IsMe);

        if (player.PingMs is { } ping) json.WriteNumber("ping", ping);
        else json.WriteNull("ping");

        json.WriteString("where", player.Where);
        json.WriteString("state", player.State.ToString().ToLowerInvariant());
        json.WriteNumber("part", Math.Clamp(player.Part, 0, 1));
        WriteText(json, "avatar", player.Avatar);
        WriteMods(json, player.Mods);
        json.WriteEndObject();
    });

    private static void WriteMods(Utf8JsonWriter json, ModDiff? mods)
    {
        if (mods is null)
        {
            json.WriteNull("mods");
            return;
        }

        json.WriteStartObject("mods");
        WriteList(json, "onlyMine", mods.OnlyMine, mod => WriteMod(json, mod));
        WriteList(json, "onlyTheirs", mods.OnlyTheirs, mod => WriteMod(json, mod));
        WriteList(json, "different", mods.Different, gap =>
        {
            json.WriteStartObject();
            json.WriteString("name", gap.Mine.Name);
            json.WriteString("mine", gap.Mine.Version);
            json.WriteString("theirs", gap.Theirs.Version);
            json.WriteEndObject();
        });
        json.WriteEndObject();
    }

    private static void WriteMod(Utf8JsonWriter json, ModEntry mod)
    {
        json.WriteStartObject();
        json.WriteString("name", mod.Name);
        json.WriteString("version", mod.Version);
        json.WriteEndObject();
    }

    private static void WriteBags(Utf8JsonWriter json, BagsPanel bags)
    {
        json.WriteStartObject("bags");
        WriteList(json, "friends", bags.Friends, friend =>
        {
            json.WriteStartObject();
            json.WriteString("name", friend.Name);
            json.WriteString("state", Name(friend.State));
            json.WriteNumber("items", friend.Items);
            json.WriteEndObject();
        });

        if (bags.Open is null) json.WriteNull("open");
        else WriteOpen(json, bags.Open);

        WriteList(json, "targets", bags.Targets, target =>
        {
            json.WriteStartObject();
            json.WriteString("owner", target.Owner.ToString(CultureInfo.InvariantCulture));
            json.WriteString("name", target.Name);
            json.WriteBoolean("isMe", target.IsMe);
            json.WriteEndObject();
        });
        json.WriteEndObject();
    }

    private static void WriteOpen(Utf8JsonWriter json, OpenBag open)
    {
        json.WriteStartObject("open");
        json.WriteString("name", open.Name);
        json.WriteString("state", Name(open.State));
        WriteList(json, "items", open.Items, item =>
        {
            json.WriteStartObject();
            json.WriteString("key", item.Item.Key);
            json.WriteNumber("id", item.Config);
            json.WriteString("name", item.Name);
            json.WriteNumber("count", item.Count);
            WriteText(json, "icon", item.Icon);
            json.WriteEndObject();
        });
        json.WriteEndObject();
    }

    private static void WriteSkin(Utf8JsonWriter json, SkinPanel skin)
    {
        json.WriteStartObject("skin");
        json.WriteNumber("chosen", skin.Chosen);
        json.WriteBoolean("asking", skin.IsAsking);
        WriteList(json, "options", skin.Options, option =>
        {
            json.WriteStartObject();
            json.WriteNumber("id", option.Row);
            json.WriteString("name", option.Name);
            json.WriteEndObject();
        });
        json.WriteEndObject();
    }

    private static void WriteList<T>(Utf8JsonWriter json, string name, IEnumerable<T> items, Action<T> write)
    {
        json.WriteStartArray(name);

        foreach (var item in items) write(item);

        json.WriteEndArray();
    }

    private static void WriteText(Utf8JsonWriter json, string name, string? text)
    {
        if (text is null) json.WriteNull(name);
        else json.WriteString(name, text);
    }

    /// <summary>Ids go as text: a Steam id is past the largest whole number JavaScript holds exactly.</summary>
    private static string Id(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Name(WindowRole role) => role.ToString().ToLowerInvariant();

    private static string Name(BagFriendState state) => state.ToString().ToLowerInvariant();
}
