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

        // The fake page throws on any markup that is not an icon, so opening each tab already proves half of this.
        AssertShowsName(page, hostIdle with { Host = hostIdle.Host with { CanHost = false } });
        AssertShowsName(page, HostileView.Of(WindowTab.Host, WindowRole.Hosting));
        AssertShowsName(page, HostileView.Of(WindowTab.Join, WindowRole.Alone));
        AssertShowsName(page, HostileView.Of(WindowTab.Join, WindowRole.Joining, new JoinProgress(JoinStep.Receiving, 0.5f, HostileView.Text)));
        AssertShowsName(page, HostileView.Of(WindowTab.Join, WindowRole.Joining, new JoinProgress(JoinStep.Rejoining, 0, HostileView.Text)));
        AssertShowsName(page, HostileView.Of(WindowTab.Bags, WindowRole.Hosting));
        AssertShowsName(page, HostileView.Of(WindowTab.Skin, WindowRole.Joined));
        AssertShowsName(page, HostileView.Of(WindowTab.Players, WindowRole.Hosting));
    }

    [Fact]
    public void The_mods_that_differ_open_under_the_player_and_close_again()
    {
        var page = new Page();

        page.Open(HostileView.Of(WindowTab.Players, WindowRole.Hosting));

        Assert.DoesNotContain("Only you have", page.Text("drawn()"));

        page.Run("press('mods', view.players[0].id)");

        Assert.Contains("Only you have", page.Text("drawn()"));

        page.Run("press('mods', view.players[0].id)");

        Assert.DoesNotContain("Only you have", page.Text("drawn()"));
    }

    [Fact]
    public void Stop_hosting_needs_a_second_click()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("press('stop')");

        Assert.DoesNotContain(Sent + "stop", page.Sends());

        page.Run("press('stop')");

        Assert.Contains(Sent + "stop", page.Sends());
    }

    [Fact]
    public void Stop_hosting_forgets_the_first_click_after_a_while()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("press('stop'); wait(); press('stop')");

        Assert.DoesNotContain(Sent + "stop", page.Sends());
    }

    [Fact]
    public void A_text_box_lets_go_of_the_keyboard_when_the_window_closes_or_the_tab_changes()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("box('password').focus(); press('tab', 'skin')");

        Assert.Equal(Sent + "focus|0", page.Sends().Last(sent => sent.Contains("focus|")));

        page.Run("press('tab', 'host'); box('password').focus(); window.__slmultiplayer.close()");

        Assert.Equal(Sent + "focus|0", page.Sends().Last(sent => sent.Contains("focus|")));
    }

    [Fact]
    public void Searching_a_bag_hides_the_rest_and_turns_Take_all_off()
    {
        var page = new Page();

        page.Open(Bag(("Tea", 1), ("Rice", 2)));
        page.Run("var find = document.querySelector('[data-find]'); find.value = 'ri'; fire(find, 'input')");

        Assert.Contains("Rice", page.Text("drawn()"));
        Assert.DoesNotContain("Tea", page.Text("drawn()"));
        Assert.Equal("true", page.Text("button('takeall').disabled"));

        page.Run("find.value = ''; fire(find, 'input')");

        Assert.Contains("Tea", page.Text("drawn()"));
        Assert.Equal("false", page.Text("button('takeall').disabled"));
    }

    [Fact]
    public void A_password_left_with_a_space_at_the_end_shows_the_way_the_host_keeps_it()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("type('password', 'abc '); box('password').blur()");

        Assert.Contains(Sent + "password|abc", page.Sends());
        Assert.DoesNotContain(Sent + "password|abc%20", page.Sends());

        page.Update(Hosting(password: "abc"));

        Assert.Equal("abc", page.Text("box('password').value"));
    }

    [Fact]
    public void A_space_typed_before_a_pause_stays_in_the_box_while_the_player_is_still_typing()
    {
        var page = new Page();

        page.Open(Hosting(password: ""));
        page.Run("type('password', 'my '); wait()");
        page.Update(Hosting(password: "my"));

        Assert.Equal("my ", page.Text("box('password').value"));

        page.Run("type('password', 'my pass'); box('password').blur()");

        Assert.Contains(Sent + "password|my%20pass", page.Sends());
    }

    [Fact]
    public void The_page_shows_the_words_it_was_sent_in_the_game_s_language_with_the_counts_filled_in()
    {
        var english = new Page();
        var chinese = new Page(isChinese: true);

        english.Open(Hosting(password: "") with { Role = WindowRole.Alone });
        chinese.Open(Hosting(password: "") with { Role = WindowRole.Alone });

        Assert.Contains("Start hosting", english.Text("drawn()"));
        Assert.DoesNotContain("Start hosting", chinese.Text("drawn()"));
        Assert.Contains("Up to 3 friends", english.Text("drawn()"));
        Assert.Contains("最多 3 位朋友", chinese.Text("drawn()"));

        english.Update(Hosting(password: ""));
        chinese.Update(Hosting(password: ""));

        Assert.Contains("0 of 3 friends", english.Text("drawn()"));
        Assert.Contains("0/3 位朋友", chinese.Text("drawn()"));
    }

    private static void AssertShowsName(Page page, WindowView view)
    {
        page.Open(view);

        Assert.Contains(HostileView.Text, page.Text("drawn()"));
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

    private static WindowView Bag(params (string Name, int Count)[] items) => Hosting(password: "") with
    {
        Tab = WindowTab.Bags,
        Bags = new BagsPanel(
            new[] { new BagFriendRow("Mia", BagFriendState.Saved, items.Length) },
            new OpenBag("Mia", BagFriendState.Saved, items.Select((item, i) => new BagItemRow(new BagItem.Kept(i + 1), 1001 + i, item.Name, item.Count, null)).ToArray()),
            new[] { new BagTarget(-1, "Me", IsMe: true) }),
    };

    private sealed class Page
    {
        private readonly Engine _engine = new();

        public Page(bool isChinese = false)
        {
            _engine.Execute(Resource("Multiplayer.Tests.PageFake.js"));
            _engine.Execute(Resource("Multiplayer.Tests.api.js"));
            _engine.Execute(Resource("Multiplayer.Tests.text.js"));
            _engine.Execute(Resource("Multiplayer.Tests.look.js"));
            _engine.Execute(PageTexts.Words.Script(isChinese));
            _engine.Execute(Resource("Multiplayer.page.js"));
        }

        // The plugin puts the JSON straight into the script, so the test does the same.
        public void Open(WindowView view) => _engine.Execute($"var view = {view.ToJson()}; window.__slmultiplayer.open(view);");

        public void Update(WindowView view) => _engine.Execute($"var view = {view.ToJson()}; window.__slmultiplayer.update(view);");

        public void Run(string script) => _engine.Execute(script);

        public string Text(string expression) => _engine.Evaluate($"String({expression})").AsString();

        public string[] Sends() => Text("posted.join('\\n')").Split('\n');

        private static string Resource(string name)
        {
            using var stream = typeof(PageTests).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name + " is not embedded in the test assembly");
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }
    }
}
