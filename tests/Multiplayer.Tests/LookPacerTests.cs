using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class LookPacerTests
{
    private const long Wait = 250;
    private const long Stove = 4_294_967_400;
    private const long Plant = 4_294_967_401;

    private const int HideBar = 1013;
    private const int ShowBar = 1019;
    private const int Cooking = 17004;
    private const int ModelState = 2028;
    private const int Talk = 1020;

    private readonly LookPacer<Kept> _pacer = new(Wait, () => new Kept());
    private readonly List<Kept> _due = new();

    [Fact]
    public void The_first_look_on_a_model_goes_at_the_end_of_the_frame()
    {
        Hear(Stove, HideBar, 1, "hide");

        Assert.Equal(new[] { "hide" }, End(0));
    }

    [Fact]
    public void An_idle_stove_hiding_its_bar_every_tick_sends_it_once()
    {
        Hear(Stove, HideBar, 1, "hide");
        End(0);

        Hear(Stove, HideBar, 1, "hide again");

        Assert.Empty(End(Wait));
        Hear(Stove, HideBar, 1, "and again");
        Assert.Empty(End(Wait * 2));
    }

    [Fact]
    public void A_cooking_bar_set_every_frame_goes_four_times_a_second_ending_on_the_newest()
    {
        Hear(Stove, Cooking, 1, "10%");
        End(0);

        Hear(Stove, Cooking, 2, "11%");
        Assert.Empty(End(16));
        Hear(Stove, Cooking, 3, "12%");
        Assert.Empty(End(32));

        Assert.Equal(new[] { "12%" }, End(Wait));
    }

    [Fact]
    public void Looks_that_draw_the_same_bar_keep_the_hosts_order()
    {
        Hear(Stove, HideBar, 1, "hide");
        End(0);
        Hear(Stove, Cooking, 5, "cooking");
        End(Wait);

        // The stove went idle: hiding the bar again must reach friends, or they'd see it cooking forever.
        Hear(Stove, HideBar, 1, "hide when done");

        Assert.Equal(new[] { "hide when done" }, End(Wait * 2));
    }

    [Fact]
    public void Held_looks_go_together_with_the_newest_of_each_kind_in_the_order_last_set()
    {
        Hear(Stove, HideBar, 1, "hide");
        End(0);

        Hear(Stove, ShowBar, 2, "show");
        Hear(Stove, Cooking, 3, "cook 1");
        End(10);
        Hear(Stove, Cooking, 4, "cook 2");
        End(20);
        Hear(Stove, ShowBar, 5, "show again");
        End(30);

        Assert.Equal(new[] { "cook 2", "show again" }, End(Wait));
    }

    [Fact]
    public void A_play_goes_right_away_after_what_was_held_before_it()
    {
        Hear(Stove, Cooking, 1, "cook 1");
        End(0);
        Hear(Stove, Cooking, 2, "cook 2");
        End(10);

        Hear(Stove, Talk, 9, "bubble");

        Assert.Equal(new[] { "cook 2", "bubble" }, End(20));
    }

    [Fact]
    public void A_bubble_said_twice_shows_twice()
    {
        Hear(Stove, Talk, 9, "bubble");
        End(0);

        Hear(Stove, Talk, 9, "bubble again");

        Assert.Equal(new[] { "bubble again" }, End(Wait));
    }

    [Fact]
    public void Parts_named_in_a_look_are_kept_apart()
    {
        Hear(Stove, ModelState, 1, "lamp on");
        Hear(Stove, ModelState, 2, "door open");

        Assert.Equal(new[] { "lamp on", "door open" }, End(0));
    }

    [Fact]
    public void The_same_named_part_set_twice_in_a_frame_goes_once()
    {
        Hear(Stove, ModelState, 1, "lamp on");
        Hear(Stove, ModelState, 1, "lamp on again");

        Assert.Equal(new[] { "lamp on again" }, End(0));
    }

    [Fact]
    public void A_look_whose_values_cant_be_compared_is_never_dropped_as_a_repeat()
    {
        _pacer.Heard(Stove, HideBar, null, LookKind.State).Name = "hide";
        End(0);

        _pacer.Heard(Stove, HideBar, null, LookKind.State).Name = "hide again";

        Assert.Equal(new[] { "hide again" }, End(Wait));
    }

    [Fact]
    public void Each_model_waits_on_its_own()
    {
        Hear(Stove, Cooking, 1, "stove");
        End(0);

        Hear(Plant, Cooking, 1, "plant");

        Assert.Equal(new[] { "plant" }, End(10));
    }

    [Fact]
    public void A_friend_who_just_came_gets_the_looks_the_game_keeps_setting()
    {
        Hear(Stove, HideBar, 1, "hide");
        End(0);

        _pacer.Forget();
        Hear(Stove, HideBar, 1, "hide for the new friend");

        Assert.Equal(new[] { "hide for the new friend" }, End(Wait));
    }

    [Fact]
    public void Values_are_reused_once_sent_so_a_busy_frame_makes_nothing_new()
    {
        var first = Hear(Stove, Cooking, 1, "cook 1");
        End(0);
        End(Wait);

        var next = Hear(Stove, Cooking, 2, "cook 2");

        Assert.Same(first, next);
    }

    private Kept Hear(long model, int key, long print, string name)
    {
        var kind = key switch
        {
            ModelState => LookKind.Named,
            Talk => LookKind.Play,
            _ => LookKind.State,
        };
        var kept = _pacer.Heard(model, key, print, kind);

        kept.Name = name;

        return kept;
    }

    private string[] End(long now)
    {
        _pacer.Frame(now, _due);

        return _due.Select(kept => kept.Name).ToArray();
    }

    private sealed class Kept
    {
        public string Name = "";
    }
}
