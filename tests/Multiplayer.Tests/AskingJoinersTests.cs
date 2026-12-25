using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// The Steam host used to let in only friends it saw playing this game. A friend set to Invisible or Offline, or
/// someone joining a Recent host they are no longer friends with, was never let in and only saw "host silent" after
/// 30 seconds. Steam says who asked to send messages, so the host lets those players in too: friends always, and
/// anyone else only when a password is set.
/// </summary>
public class AskingJoinersTests
{
    private const string ModVersion = "0.4.0";
    private const string GameBuild = "1.1.21271";
    private const ulong Ann = 76561198000000001;
    private const ulong Cy = 76561198000000003;

    private static readonly IReadOnlyList<ModEntry> NoMods = Array.Empty<ModEntry>();

    private readonly AskingHostLink _link = new();
    private readonly FakeHostGame _game = new();

    private Hosting Host() => new(_link, new HostSession(_link, _game, ModVersion, GameBuild, mostFriends: 3, now: 0), ModVersion, 0);

    private void Writes(ulong player, string name, string password)
    {
        _link.Arrive(player, new JoinDetails(password, NoMods));
        _link.Arrive(player, new Hello(ModVersion, GameBuild, name));
        _link.Ask(player);
    }

    [Fact]
    public void A_friend_who_shows_as_offline_is_let_in_when_they_ask()
    {
        // Invisible or Offline: Steam lists the friend but shows them in no game.
        _link.SteamFriends.Add(new SteamFriend(Ann, "Ann", 0, ""));
        var host = Host();

        Writes(Ann, "Ann", "");
        host.Frame(0.1);

        Assert.Single(_link.Out.To<Welcome>(Ann));
    }

    [Fact]
    public void Someone_no_longer_a_friend_is_let_in_with_the_password()
    {
        var host = Host();
        host.Session.Password = "fox";

        Writes(Cy, "Cy", "fox");
        host.Frame(0.1);

        Assert.Single(_link.Out.To<Welcome>(Cy));
    }

    /// <summary>A Steam id is easy to look up, so with no password it must not be enough to get in.</summary>
    [Fact]
    public void A_stranger_on_Steam_stays_out_while_no_password_is_set()
    {
        _link.SteamFriends.Add(new SteamFriend(Ann, "Ann", 0, ""));
        var log = new List<string>();
        var host = new Hosting(_link, new HostSession(_link, _game, ModVersion, GameBuild, mostFriends: 3, now: 0), ModVersion, 0, log.Add);

        Writes(Cy, "Cy", "");
        host.Frame(0.1);
        _link.Ask(Cy);
        host.Frame(0.2);

        Assert.Empty(_link.Out.To<Welcome>(Cy));
        Assert.Empty(host.Session.Friends);
        Assert.Contains(Cy.ToString(), Assert.Single(log));
    }

    [Fact]
    public void Hosting_on_the_local_network_too_still_lets_in_who_asked_over_Steam()
    {
        var both = new BothLinks(new FakeSteam(), _link);
        var host = new Hosting(both, new HostSession(both, _game, ModVersion, GameBuild, mostFriends: 3, now: 0), ModVersion, 0);
        host.Session.Password = "fox";

        Writes(Cy, "Cy", "fox");
        host.Frame(0.1);

        Assert.Single(_link.Out.To<Welcome>(Cy));
    }

    [Fact]
    public void Someone_let_in_this_way_still_needs_the_password()
    {
        var host = Host();
        host.Session.Password = "fox";

        Writes(Cy, "Cy", "wolf");
        host.Frame(0.1);

        Assert.Equal(RefuseReason.WrongPassword, Assert.Single(_link.Out.To<Refuse>(Cy)).Reason);
        Assert.Empty(_link.Out.To<Welcome>(Cy));
        Assert.Empty(host.Session.Friends);
    }

    [Fact]
    public void Nobody_who_did_not_ask_and_is_not_in_this_game_is_let_in()
    {
        var host = Host();

        _link.Arrive(Cy, new Hello(ModVersion, GameBuild, "Cy"));

        for (var now = 0.0; now <= 3; now += 0.5) host.Frame(now);

        Assert.Empty(_link.Out.To<Welcome>(Cy));
    }

    /// <summary>Steam as a host sees it, and like Steam it says who asked to send messages.</summary>
    private sealed class AskingHostLink : FakeSteam, IHostLink
    {
        private readonly HashSet<ulong> _accepted = new();
        private readonly List<ulong> _asking = new();

        /// <summary>A player asking to send messages, the way Steam's session request says so.</summary>
        public void Ask(ulong player) => _asking.Add(player);

        public void TakeAsking(List<ulong> into)
        {
            into.AddRange(_asking);
            _asking.Clear();
        }

        public void Accept(ulong player)
        {
            if (HasWaiting(player)) _accepted.Add(player);
        }

        public void StartHosting(string modVersion)
        {
        }

        public void StopHosting()
        {
        }

        protected override bool IsLetThrough(ulong player) => _accepted.Contains(player);
    }
}
