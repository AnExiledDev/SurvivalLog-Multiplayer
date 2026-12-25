using System;
using System.Globalization;
using System.Linq;

namespace Multiplayer.Core;

public enum WindowTab
{
    Host,
    Join,
    Players,
    Bags,
    Skin,
}

/// <summary>An item in the bag the host opened: one in a friend's character in the world, or one in a kept bag by its place.</summary>
public abstract record BagItem
{
    private BagItem() { }

    public sealed record Live(long ItemId) : BagItem;

    public sealed record Kept(int Index) : BagItem;

    /// <summary>How the page names the item: "l" and the item id, or "k" and its place in the kept bag.</summary>
    public string Key => this switch
    {
        Live live => "l" + live.ItemId.ToString(CultureInfo.InvariantCulture),
        Kept kept => "k" + kept.Index.ToString(CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException($"no key for {GetType().Name}"),
    };

    public static BagItem? Parse(string key)
    {
        if (key.Length < 2) return null;

        var number = key.AsSpan(1);

        return key[0] switch
        {
            'l' when long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var id) => new Live(id),
            'k' when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var index) => new Kept(index),
            _ => null,
        };
    }
}

/// <summary>
/// What the Multiplayer window asked for. The page sends "verb|arg|arg", each argument URI-encoded so a password or
/// a name can hold any character, a bar included.
/// </summary>
public abstract record WindowCommand
{
    private WindowCommand() { }

    /// <summary>The page's script loaded and can be drawn.</summary>
    public sealed record Ready : WindowCommand;

    /// <summary>The page has no script, so the window can't open.</summary>
    public sealed record NoScript : WindowCommand;

    public sealed record Close : WindowCommand;

    public sealed record ShowTab(WindowTab Tab) : WindowCommand;

    /// <summary>A text box took or lost the keyboard.</summary>
    public sealed record Typing(bool IsTyping) : WindowCommand;

    public sealed record StartHosting : WindowCommand;

    public sealed record StopHosting : WindowCommand;

    public sealed record SetPassword(string Password) : WindowCommand;

    public sealed record SetName(string Name) : WindowCommand;

    public sealed record SetPort(int Port) : WindowCommand;

    public sealed record Copy(string Text) : WindowCommand;

    /// <summary>Asks for what the clipboard holds, for the address box.</summary>
    public sealed record Paste : WindowCommand;

    /// <summary>Asks for this computer's address on the internet, which only a website can say.</summary>
    public sealed record LookUpPublic : WindowCommand;

    public sealed record Join(string Address, string Password) : WindowCommand;

    public sealed record JoinSteam(ulong Host, string Password) : WindowCommand;

    public sealed record Forget(string Address) : WindowCommand;

    public sealed record Leave : WindowCommand;

    /// <summary>Opens Steam's window for inviting friends.</summary>
    public sealed record Invite : WindowCommand;

    public sealed record Kick(ulong Player) : WindowCommand;

    public sealed record OpenBag(string Name) : WindowCommand;

    /// <summary>Moves one item from the open bag into <paramref name="Target"/>, the host's character or one of its boxes.</summary>
    public sealed record Take(BagItem Item, long Target) : WindowCommand;

    public sealed record TakeAll(long Target) : WindowCommand;

    /// <summary>Picks a look for the player's character: a row of <see cref="Skins.All"/>, or <see cref="Skins.Normal"/>.</summary>
    public sealed record ChooseSkin(int Skin) : WindowCommand;

    /// <summary>What the page puts in front of every message it sends this mod.</summary>
    public const string Prefix = "slmod|multiplayer|";

    /// <summary>The command in a whole message from the page, prefix included, or null when it isn't one.</summary>
    public static WindowCommand? FromPage(string message) =>
        message.StartsWith(Prefix, StringComparison.Ordinal) ? Parse(message.Substring(Prefix.Length)) : null;

    /// <summary>
    /// Just the command's name out of a whole message, for the log. What comes after it can be a password the player
    /// typed, and players post their logs.
    /// </summary>
    public static string NameIn(string message)
    {
        var rest = message.StartsWith(Prefix, StringComparison.Ordinal) ? message.Substring(Prefix.Length) : message;
        var end = rest.IndexOf('|');

        return end < 0 ? rest : rest.Substring(0, end);
    }

    /// <summary>The command in <paramref name="message"/>, or null for one this mod doesn't know or can't read.</summary>
    public static WindowCommand? Parse(string message)
    {
        var parts = message.Split('|');
        var args = parts.Skip(1).Select(Uri.UnescapeDataString).ToArray();

        return (parts[0], args.Length) switch
        {
            ("ready", 0) => new Ready(),
            ("noscript", 0) => new NoScript(),
            ("close", 0) => new Close(),
            ("tab", 1) => TabNamed(args[0]) is { } tab ? new ShowTab(tab) : null,
            ("focus", 1) => args[0] switch { "1" => new Typing(true), "0" => new Typing(false), _ => null },
            ("host", 0) => new StartHosting(),
            ("stop", 0) => new StopHosting(),
            ("password", 1) => new SetPassword(args[0]),
            ("name", 1) => new SetName(args[0]),
            ("port", 1) => int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? new SetPort(port) : null,
            ("copy", 1) => new Copy(args[0]),
            ("paste", 0) => new Paste(),
            ("lookup", 0) => new LookUpPublic(),
            ("join", 2) => new Join(args[0], args[1]),
            ("joinsteam", 2) => PlayerId(args[0]) is { } host ? new JoinSteam(host, args[1]) : null,
            ("forget", 1) => new Forget(args[0]),
            ("leave", 0) => new Leave(),
            ("invite", 0) => new Invite(),
            ("kick", 1) => PlayerId(args[0]) is { } player ? new Kick(player) : null,
            ("bag", 1) => new OpenBag(args[0]),
            ("take", 2) => BagItem.Parse(args[0]) is { } item && Owner(args[1]) is { } target ? new Take(item, target) : null,
            ("takeall", 1) => Owner(args[0]) is { } target ? new TakeAll(target) : null,
            ("skin", 1) => int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var skin) ? new ChooseSkin(skin) : null,
            _ => null,
        };
    }

    public static string TabName(WindowTab tab) => tab.ToString().ToLowerInvariant();

    private static WindowTab? TabNamed(string name) => name switch
    {
        "host" => WindowTab.Host,
        "join" => WindowTab.Join,
        "players" => WindowTab.Players,
        "bags" => WindowTab.Bags,
        "skin" => WindowTab.Skin,
        _ => null,
    };

    /// <summary>A player id: a network player's small number or a Steam id. Never 0.</summary>
    private static ulong? PlayerId(string text) =>
        ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var player) && player != 0 ? player : null;

    private static long? Owner(string text) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var owner) ? owner : null;
}
