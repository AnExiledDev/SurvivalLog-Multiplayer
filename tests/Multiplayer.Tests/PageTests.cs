using Jint;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>The shipped page.js, run in Jint on a fake page and fed views the way the plugin sends them.</summary>
public class PageTests
{
    private const string Sent = "slmod|multiplayer|";

    [Fact]
    public void Every_name_and_address_on_every_tab_shows_as_text_and_never_as_a_tag()
    {
        var page = new Page();
        var hostIdle = HostileView.Of(WindowTab.Host, WindowRole.Alone);

        page.Open(hostIdle with { Host = hostIdle.Host with { CanHost = false } });
        page.Open(HostileView.Of(WindowTab.Host, WindowRole.Hosting));
        page.Open(HostileView.Of(WindowTab.Join, WindowRole.Alone));
        page.Open(HostileView.Of(WindowTab.Join, WindowRole.Joining, new JoinProgress(JoinStep.Receiving, 0.5f, HostileView.Text)));
        page.Open(HostileView.Of(WindowTab.Join, WindowRole.Joining, new JoinProgress(JoinStep.Rejoining, 0, HostileView.Text)));
        page.Open(HostileView.Of(WindowTab.Players, WindowRole.Hosting));
        page.Run("press({ act: 'mods', id: view.players[0].id })");
        page.Open(HostileView.Of(WindowTab.Bags, WindowRole.Hosting));
        page.Open(HostileView.Of(WindowTab.Skin, WindowRole.Joined));

        var drawn = page.Text("drawn()");

        Assert.DoesNotContain("<x-evil", drawn);
        Assert.DoesNotContain("a\"b", drawn);
        Assert.DoesNotContain("b'c", drawn);
        // The names really were drawn, as text, including the mod list that opens on a click.
        Assert.Contains("a&quot;b&#39;c&lt;/script&gt;&lt;x-evil onerror=alert(1)&gt;", drawn);
        Assert.Contains("mods-detail", drawn);
    }

    [Fact]
    public void A_password_left_with_a_space_at_the_end_shows_the_way_the_host_keeps_it()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("type('password', 'abc '); leave('password')");

        Assert.Contains(Sent + "password|abc", page.Sends());
        Assert.DoesNotContain(Sent + "password|abc%20", page.Sends());

        page.Update(Hosting(password: "abc"));

        Assert.Contains("value=\"abc\"", page.Text("lastWith('data-field=\"password\"')"));
    }

    [Fact]
    public void A_space_typed_before_a_pause_stays_in_the_box_while_the_player_is_still_typing()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("type('password', 'my '); wait()");
        page.Update(Hosting(password: "my"));

        Assert.Contains("value=\"my \"", page.Text("lastWith('data-field=\"password\"')"));

        page.Run("type('password', 'my pass'); leave('password')");

        Assert.Contains(Sent + "password|my%20pass", page.Sends());
    }

    [Fact]
    public void The_page_shows_the_words_it_was_sent_in_the_game_s_language_with_the_counts_filled_in()
    {
        var english = new Page();
        var chinese = new Page(isChinese: true);

        english.Open(Hosting(password: "") with { Role = WindowRole.Alone });
        english.Update(Hosting(password: ""));
        chinese.Open(Hosting(password: "") with { Role = WindowRole.Alone });
        chinese.Update(Hosting(password: ""));

        Assert.Contains("Up to 3 friends", english.Text("drawn()"));
        Assert.Contains("0 of 3 friends", english.Text("drawn()"));
        Assert.Contains("Start hosting", english.Text("drawn()"));
        Assert.Contains("最多 3 位朋友", chinese.Text("drawn()"));
        Assert.Contains("0/3 位朋友", chinese.Text("drawn()"));
        Assert.DoesNotContain("Start hosting", chinese.Text("drawn()"));
    }

    private static WindowView Hosting(string password) => new(
        WindowTab.Host,
        WindowRole.Hosting,
        Hotkey: "F7",
        new HostPanel(true, null, 27960, new[] { "192.168.1.20:27960" }, new PublicAddress.Hidden(), password, HasSteam: true, Friends: 0, MostFriends: 3),
        JoinPanel.Empty,
        Array.Empty<PlayerRow>(),
        null,
        SkinPanel.Empty);

    private sealed class Page
    {
        private readonly Engine _engine = new();

        public Page(bool isChinese = false)
        {
            _engine.Execute(Resource("Multiplayer.Tests.PageFake.js"));
            _engine.Execute(Resource("Multiplayer.Tests.text.js"));
            _engine.Execute(PageTexts.Words.Script(isChinese));
            _engine.Execute(Resource("Multiplayer.page.js"));
        }

        // The plugin puts the JSON straight into the script, so the test does the same.
        public void Open(WindowView view) => _engine.Execute($"var view = {view.ToJson()}; window.__slmultiplayer.open(view);");

        public void Update(WindowView view) => _engine.Execute($"var view = {view.ToJson()}; window.__slmultiplayer.update(view);");

        public void Run(string script) => _engine.Execute(script);

        public string Text(string expression) => _engine.Evaluate($"String({expression})").AsString();

        public string[] Sends() => Text("sent.join('\\n')").Split('\n');

        private static string Resource(string name)
        {
            using var stream = typeof(PageTests).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name + " is not embedded in the test assembly");
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }
    }
}
