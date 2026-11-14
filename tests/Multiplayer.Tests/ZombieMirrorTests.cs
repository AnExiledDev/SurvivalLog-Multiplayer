using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ZombieMirrorTests
{
    private static readonly HashSet<long> NoneHere = new();

    [Fact]
    public void A_zombie_the_friend_lacks_is_made()
    {
        var changes = new ZombieMirror().Heard(List(Seen(5)), NoneHere.Contains);

        Assert.Equal(new[] { Seen(5) }, changes.Make);
        Assert.Empty(changes.Health);
        Assert.Empty(changes.Gone);
    }

    [Fact]
    public void A_zombie_that_could_not_be_made_is_not_tried_again_while_the_host_keeps_it()
    {
        var mirror = new ZombieMirror();

        mirror.Heard(List(Seen(5)), NoneHere.Contains);

        Assert.Empty(mirror.Heard(List(Seen(5)), NoneHere.Contains).Make);
    }

    [Fact]
    public void A_zombie_already_dead_on_the_host_is_not_made()
    {
        Assert.Empty(new ZombieMirror().Heard(List(Seen(5, hp: 0)), NoneHere.Contains).Make);
    }

    [Fact]
    public void A_zombie_here_gets_its_health_the_first_time_then_only_when_it_changes()
    {
        var mirror = new ZombieMirror();
        var here = new HashSet<long> { 5 };

        Assert.Equal(new[] { Seen(5, hp: 80) }, mirror.Heard(List(Seen(5, hp: 80)), here.Contains).Health);
        Assert.Empty(mirror.Heard(List(Seen(5, hp: 80)), here.Contains).Health);
        Assert.Equal(new[] { Seen(5, hp: 60) }, mirror.Heard(List(Seen(5, hp: 60)), here.Contains).Health);
        Assert.Equal(new[] { Seen(5, hp: 60, max: 120) }, mirror.Heard(List(Seen(5, hp: 60, max: 120)), here.Contains).Health);
    }

    [Fact]
    public void A_zombie_made_here_gets_its_health_once_it_is_here()
    {
        var mirror = new ZombieMirror();
        var here = new HashSet<long>();

        mirror.Heard(List(Seen(5, hp: 80)), here.Contains);
        here.Add(5);

        Assert.Equal(new[] { Seen(5, hp: 80) }, mirror.Heard(List(Seen(5, hp: 80)), here.Contains).Health);
    }

    [Fact]
    public void A_zombie_that_leaves_the_list_is_gone_once()
    {
        var mirror = new ZombieMirror();
        var here = new HashSet<long> { 5, 6 };

        mirror.Heard(List(Seen(5), Seen(6)), here.Contains);

        Assert.Equal(new long[] { 5 }, mirror.Heard(List(Seen(6)), here.Contains).Gone);
        Assert.Empty(mirror.Heard(List(Seen(6)), here.Contains).Gone);
    }

    [Fact]
    public void A_zombie_that_was_tried_but_never_here_is_still_gone_when_the_host_loses_it()
    {
        var mirror = new ZombieMirror();

        mirror.Heard(List(Seen(5)), NoneHere.Contains);

        Assert.Equal(new long[] { 5 }, mirror.Heard(List(), NoneHere.Contains).Gone);
    }

    [Fact]
    public void A_zombie_made_and_seen_here_is_gone_only_once()
    {
        var mirror = new ZombieMirror();
        var here = new HashSet<long>();

        mirror.Heard(List(Seen(5)), here.Contains);
        here.Add(5);
        mirror.Heard(List(Seen(5)), here.Contains);

        Assert.Equal(new long[] { 5 }, mirror.Heard(List(), here.Contains).Gone);
    }

    [Fact]
    public void A_zombie_id_that_comes_back_after_it_was_gone_is_made_again()
    {
        var mirror = new ZombieMirror();

        mirror.Heard(List(Seen(5)), NoneHere.Contains);
        mirror.Heard(List(), NoneHere.Contains);

        Assert.Equal(new[] { Seen(5) }, mirror.Heard(List(Seen(5)), NoneHere.Contains).Make);
    }

    [Fact]
    public void A_body_lies_there_then_fades_then_is_taken_away()
    {
        var mirror = new ZombieMirror();

        mirror.Bury(77, 10);

        Assert.Equal("fade: | remove:", Due(mirror, 10 + ZombieMirror.LieSeconds - 0.01));
        Assert.Equal("fade:77 | remove:", Due(mirror, 10 + ZombieMirror.LieSeconds));
        Assert.Equal("fade: | remove:", Due(mirror, 10 + ZombieMirror.LieSeconds + ZombieMirror.FadeSeconds - 0.01));
        Assert.Equal("fade: | remove:77", Due(mirror, 10 + ZombieMirror.LieSeconds + ZombieMirror.FadeSeconds));
        Assert.Equal("fade: | remove:", Due(mirror, 100));
    }

    [Fact]
    public void A_body_found_late_still_fades_before_it_is_taken_away()
    {
        var mirror = new ZombieMirror();

        mirror.Bury(77, 10);

        Assert.Equal("fade:77 | remove:77", Due(mirror, 100));
    }

    private static string Due(ZombieMirror mirror, double now)
    {
        var fade = new List<long>();
        var remove = new List<long>();

        mirror.TakeDue(now, fade, remove);

        return $"fade:{string.Join(",", fade)} | remove:{string.Join(",", remove)}";
    }

    private static ZombieSeen Seen(long agent, int hp = 100, int max = 100) => new(agent, 9001, 1, Pose.Origin, hp, max);

    private static Zombies List(params ZombieSeen[] alive) => new(alive);
}
