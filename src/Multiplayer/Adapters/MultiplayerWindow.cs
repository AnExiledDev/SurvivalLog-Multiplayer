using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Web;
using Multiplayer.Core;
using UnityEngine;

namespace Multiplayer.Adapters;

/// <summary>What the Multiplayer window needs from the rest of the mod.</summary>
internal interface IWindowOwner
{
    /// <summary>The tab the window opens on when the player didn't pick one.</summary>
    WindowTab DefaultTab { get; }

    WindowView View(WindowTab tab);

    /// <summary>A Steam picture as a data address, or null while Steam is still loading it or the player has none.</summary>
    string? Avatar(ulong player);

    /// <summary>Does what the page asked, for everything the window doesn't handle itself.</summary>
    void Handle(WindowCommand command);
}

/// <summary>
/// The Multiplayer window in the game's web UI: opening and closing it, the keyboard while a text box has it, and
/// sending the page what to draw.
/// </summary>
internal sealed class MultiplayerWindow
{
    /// <summary>The name the window holds the game's keys and clicks under.</summary>
    private const string WindowName = "Multiplayer.window";

    // Pings, a save coming in and the Steam hosts list change with no event to hang on, so the open window looks again
    // twice a second, and sends the page a new view only when something in it changed.
    private const double RefreshSeconds = 0.5;

    private readonly IWindowOwner _owner;
    private readonly Action<string> _log;
    private readonly WebPage _page;
    private readonly PageMailbox _inbox = PageInbox.Listen(WindowCommand.Prefix);
    private readonly WebKeyboard _keyboard = new();
    private readonly HashSet<ulong> _sentAvatars = new();
    private readonly HashSet<int> _sentSkinPictures = new();
    private WindowTab _tab;
    private string? _lastView;
    private double _nextRefresh;

    public MultiplayerWindow(IWindowOwner owner, Action<string> log)
    {
        _owner = owner;
        _log = log;
        _page = new WebPage(typeof(Plugin).Assembly, "Multiplayer.page.js", "window.__slmultiplayer", WindowCommand.Prefix + "noscript", log)
        {
            Name = "window",
            Words = PageTexts.Words.Script,
            ToolkitScripts = new[] { WebPage.Text, WebPage.Look },
        };
    }

    public KeyCode Key { get; set; } = KeyCode.None;

    public bool IsOpen { get; private set; }

    public WindowTab Tab => _tab;

    /// <summary>Once a frame: the hotkey, what the page sent, and a fresh view while the window is open.</summary>
    public void Frame(double now)
    {
        // While a text box has the keyboard, here or in another mod's window, the key is typing, not a toggle.
        if (!_keyboard.IsClaimed && Key != KeyCode.None && Input.GetKeyDown(Key) && !Typing.IsActive) Toggle();

        while (_inbox.TryTake(out var message))
        {
            try
            {
                if (WindowCommand.FromPage(message) is { } command) Handle(command);
                else _log($"The window sent something this version doesn't know: {WindowCommand.NameIn(message)}");
            }
            catch (Exception ex)
            {
                _log($"The window's \"{WindowCommand.NameIn(message)}\" failed: {ex}");
                Notice(Text.Say(Texts.Window.DidntWork), isError: true);
            }
        }

        if (!IsOpen) return;

        _page.KeepInstalled(now);

        if (now < _nextRefresh) return;

        _nextRefresh = now + RefreshSeconds;
        Send(isOpening: false);
    }

    /// <summary>Opens the window, on <paramref name="tab"/> or the owner's pick. The Multiplayer button always opens it.</summary>
    public void Open(WindowTab? tab = null)
    {
        _tab = tab ?? _owner.DefaultTab;

        // A page with no script answers with noscript, the script goes in, and its ready opens the window again.
        if (!Send(isOpening: true)) return;

        if (!IsOpen) InputGate.Opened(WindowName);

        IsOpen = true;
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        _keyboard.Release();
        _page.Call("close()");
        InputGate.Closed(WindowName);
    }

    /// <summary>Draws the window again soon, after something changed that the page should show.</summary>
    public void Refresh() => _nextRefresh = 0;

    /// <summary>A short line at the bottom of the window, for a moment.</summary>
    public void Notice(string text, bool isError = false)
    {
        if (IsOpen) _page.Call($"notice({JsText.Literal(text)},{JsText.Literal(isError ? "error" : "info")})");
    }

    private void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    private void Handle(WindowCommand command)
    {
        switch (command)
        {
            case WindowCommand.Ready:
                _sentAvatars.Clear();
                _sentSkinPictures.Clear();
                _lastView = null;

                // A reload while open lost what was on screen; this draws it again.
                if (IsOpen) Send(isOpening: true);

                break;
            case WindowCommand.NoScript:
                _page.Install();
                break;
            case WindowCommand.Close:
                Close();
                break;
            case WindowCommand.ShowTab show:
                _tab = show.Tab;
                Refresh();
                break;
            case WindowCommand.Typing typing:
                if (typing.IsTyping && IsOpen) _keyboard.Claim();
                else _keyboard.Release();

                break;
            // The page shows its own tick on the button, so there's no notice here.
            case WindowCommand.Copy copy:
                GUIUtility.systemCopyBuffer = copy.Text;
                break;
            case WindowCommand.Paste:
                _page.Call($"pasted({JsText.Literal(GUIUtility.systemCopyBuffer ?? "")})");
                break;
            default:
                _owner.Handle(command);
                Refresh();
                break;
        }
    }

    /// <summary>Sends the view when it changed, or always when opening. False when the web view isn't there.</summary>
    private bool Send(bool isOpening)
    {
        var view = _owner.View(_tab);
        var json = view.ToJson();

        if (!isOpening && json == _lastView)
        {
            SendPictures(view);
            return true;
        }

        if (!_page.Call($"{(isOpening ? "open" : "update")}({json})")) return false;

        _lastView = json;
        SendPictures(view);

        return true;
    }

    /// <summary>
    /// Pictures go on their own, once each, so the view sent twice a second stays small. The page shows initials until
    /// a Steam picture arrives, and an empty card until a skin's picture does.
    /// </summary>
    private void SendPictures(WindowView view)
    {
        foreach (var player in view.Players) SendAvatar(player.Id);
        foreach (var host in view.Join.SteamHosts) SendAvatar(host.Id);

        if (_tab != WindowTab.Skin) return;

        foreach (var option in view.Skin.Options) SendSkinPicture(option.Row);
    }

    private void SendAvatar(ulong player)
    {
        if (BothLinks.IsLan(player) || _sentAvatars.Contains(player) || _owner.Avatar(player) is not { } url) return;

        if (_page.Call($"avatar({JsText.Literal(player.ToString(CultureInfo.InvariantCulture))},{JsText.Literal(url)})")) _sentAvatars.Add(player);
    }

    private void SendSkinPicture(int row)
    {
        if (_sentSkinPictures.Contains(row) || SkinPicture(row) is not { } url) return;

        if (_page.Call($"skinPic({row.ToString(CultureInfo.InvariantCulture)},{JsText.Literal(url)})")) _sentSkinPictures.Add(row);
    }

    /// <summary>A skin's picture as a data address, from the pictures built into the mod, or null when it has none.</summary>
    private static string? SkinPicture(int row)
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream($"Multiplayer.Skins.{row.ToString(CultureInfo.InvariantCulture)}.png");

        if (stream is null) return null;

        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);

        return "data:image/png;base64," + Convert.ToBase64String(bytes.ToArray());
    }
}
