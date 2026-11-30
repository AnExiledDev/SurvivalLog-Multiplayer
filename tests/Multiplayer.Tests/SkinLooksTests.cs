using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class SkinLooksTests
{
    private const int Veteran = 1004;
    private const int Doctor = 1003;

    private static Dictionary<long, int> Picks(params (long Body, int Row)[] picks) => picks.ToDictionary(pick => pick.Body, pick => pick.Row);

    [Fact]
    public void The_same_picks_arriving_again_change_nothing()
    {
        var looks = new SkinLooks();

        Assert.True(looks.Take(Picks((500, Veteran), (600, Doctor))));
        Assert.False(looks.Take(Picks((600, Doctor), (500, Veteran))));
    }

    [Fact]
    public void A_look_that_failed_is_not_tried_again_each_time_the_same_picks_arrive()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));
        looks.Failed(500, Veteran);

        Assert.False(looks.Take(Picks((500, Veteran))));
        Assert.False(looks.ShouldTry(500, Veteran));
    }

    [Fact]
    public void A_new_pick_for_a_character_is_tried_even_after_the_old_one_failed()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));
        looks.Failed(500, Veteran);

        Assert.True(looks.Take(Picks((500, Doctor))));
        Assert.True(looks.ShouldTry(500, Doctor));
    }

    [Fact]
    public void A_failure_on_one_character_does_not_stop_the_same_look_on_another()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran), (600, Veteran)));
        looks.Failed(500, Veteran);

        Assert.True(looks.ShouldTry(600, Veteran));
    }

    [Fact]
    public void A_shown_look_comes_off_when_the_pick_changes_or_the_character_drops_out()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Doctor)));

        Assert.True(looks.IsStale(500, Veteran));
        Assert.True(looks.IsStale(600, Veteran));
        Assert.False(looks.IsStale(500, Doctor));
    }

    [Fact]
    public void A_new_model_gets_its_character_s_look_and_another_try_after_a_failure()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));
        looks.Failed(500, Veteran);

        Assert.Equal(Veteran, looks.ForNewModel(500));
        Assert.True(looks.ShouldTry(500, Veteran));
    }

    [Fact]
    public void A_new_model_for_a_character_nobody_picked_a_look_for_gets_none()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));

        Assert.Null(looks.ForNewModel(600));
    }

    [Fact]
    public void A_new_session_starts_with_no_picks_and_no_failures()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));
        looks.Failed(500, Veteran);
        looks.Clear();

        Assert.True(looks.ShouldTry(500, Veteran));
        Assert.Null(looks.ForNewModel(500));
        Assert.True(looks.Take(Picks((500, Veteran))));
    }

    [Fact]
    public void Dropping_every_pick_is_a_change()
    {
        var looks = new SkinLooks();

        looks.Take(Picks((500, Veteran)));

        Assert.True(looks.Take(Picks()));
        Assert.True(looks.IsStale(500, Veteran));
    }
}
