using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FurnitureTurnsTests
{
    private const long Host = 1;
    private const long Friend = 2;
    private const long SecondFriend = 3;
    private const long Oven = 100;
    private const long Bed = 200;

    private static readonly CharacterAction Cooking = new(Oven, IsWalk: false);
    private static readonly CharacterAction WalkingToOven = new(Oven, IsWalk: true);
    private static readonly CharacterAction Sleeping = new(Bed, IsWalk: false);

    private static PlayerDoing Doing(long agent, CharacterAction? now, CharacterAction? next = null) => new(agent, now, next);

    [Fact]
    public void A_friend_waits_while_the_host_cooks()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Oven, new[] { Doing(Host, Cooking) }));
    }

    [Fact]
    public void A_wait_is_announced_once()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);

        Assert.Equal(Turn.KeepWaiting, turns.Next(Friend, Oven, hostCooking));
        Assert.Equal(Turn.KeepWaiting, turns.Next(Friend, Oven, hostCooking));
    }

    [Fact]
    public void The_friend_starts_once_the_host_is_done()
    {
        var turns = new FurnitureTurns();

        turns.Next(Friend, Oven, new[] { Doing(Host, Cooking) });

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, null) }));
    }

    [Fact]
    public void Nobody_else_around_means_go()
    {
        Assert.Equal(Turn.Go, new FurnitureTurns().Next(Friend, Oven, Array.Empty<PlayerDoing>()));
    }

    [Fact]
    public void A_character_never_waits_for_itself()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Friend, Cooking) }));
    }

    [Fact]
    public void Walking_to_the_furniture_doesnt_hold_it()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, WalkingToOven, Cooking) }));
    }

    [Fact]
    public void Someone_using_other_furniture_doesnt_hold_this_one()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, Sleeping) }));
    }

    [Fact]
    public void The_host_keeps_the_oven_between_two_meals_in_a_row()
    {
        var turns = new FurnitureTurns();

        turns.Next(Friend, Oven, new[] { Doing(Host, Cooking) });

        Assert.Equal(Turn.KeepWaiting, turns.Next(Friend, Oven, new[] { Doing(Host, null, Cooking) }));
    }

    [Fact]
    public void Whoever_got_the_oven_keeps_it_between_uses()
    {
        var turns = new FurnitureTurns();

        turns.Next(Host, Oven, Array.Empty<PlayerDoing>());

        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Oven, new[] { Doing(Host, null, Cooking) }));
    }

    [Fact]
    public void Someone_who_didnt_use_it_last_doesnt_keep_it_between_actions()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, null, Cooking) }));
    }

    [Fact]
    public void Two_players_waiting_for_the_same_oven_dont_wait_for_each_other_forever()
    {
        var turns = new FurnitureTurns();

        turns.Next(Friend, Oven, new[] { Doing(Host, null, Cooking), Doing(SecondFriend, Cooking) });
        turns.Next(Host, Oven, new[] { Doing(Friend, null, Cooking), Doing(SecondFriend, Cooking) });

        // The second friend is done and both of the others want the oven next: the first to ask gets it.
        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, null, Cooking), Doing(SecondFriend, null) }));
        Assert.Equal(Turn.KeepWaiting, turns.Next(Host, Oven, new[] { Doing(Friend, Cooking), Doing(SecondFriend, null) }));
    }

    [Fact]
    public void Waiting_for_other_furniture_is_a_new_wait()
    {
        var turns = new FurnitureTurns();

        turns.Next(Friend, Oven, new[] { Doing(Host, Cooking) });

        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Bed, new[] { Doing(Host, Sleeping) }));
    }

    [Fact]
    public void Doing_something_else_in_between_makes_the_next_wait_a_new_one()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);
        turns.NotWaiting(Friend);

        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Oven, hostCooking));
    }

    [Fact]
    public void A_player_who_cancelled_a_wait_hears_about_the_next_one()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);
        Assert.True(turns.IsWaiting(Friend));

        turns.NotWaiting(Friend);
        Assert.False(turns.IsWaiting(Friend));

        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Oven, hostCooking));
    }

    [Fact]
    public void A_player_whose_turn_came_isnt_waiting()
    {
        var turns = new FurnitureTurns();

        turns.Next(Friend, Oven, new[] { Doing(Host, Cooking) });
        turns.Next(Friend, Oven, new[] { Doing(Host, null) });

        Assert.False(turns.IsWaiting(Friend));
    }

    [Fact]
    public void A_friend_who_left_while_waiting_hears_about_the_wait_after_joining_back()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);
        turns.Left(Friend);

        Assert.False(turns.IsWaiting(Friend));
        Assert.Equal(Turn.StartWaiting, turns.Next(Friend, Oven, hostCooking));
    }

    [Fact]
    public void A_friend_who_left_doesnt_keep_the_oven_they_used_last()
    {
        var turns = new FurnitureTurns();

        Assert.Equal(Turn.Go, turns.Next(Friend, Oven, new[] { Doing(Host, null) }));

        turns.Left(Friend);

        // Back in, with the oven first in their queue but not started yet.
        Assert.Equal(Turn.Go, turns.Next(Host, Oven, new[] { Doing(Friend, null, Cooking) }));
    }

    [Fact]
    public void Someone_else_leaving_doesnt_end_a_wait()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);
        turns.Left(SecondFriend);

        Assert.Equal(Turn.KeepWaiting, turns.Next(Friend, Oven, hostCooking));
    }

    [Fact]
    public void Each_player_waits_on_their_own()
    {
        var turns = new FurnitureTurns();
        var hostCooking = new[] { Doing(Host, Cooking) };

        turns.Next(Friend, Oven, hostCooking);

        Assert.Equal(Turn.StartWaiting, turns.Next(SecondFriend, Oven, hostCooking));
    }
}
