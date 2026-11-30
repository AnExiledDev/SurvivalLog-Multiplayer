using System;
using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class EveryoneElseTests
{
    private const long Host = 1;
    private const long Anker = 2;
    private const long Bea = 3;
    private const long Zombie = 40;

    private readonly EveryoneElse _everyone = new();
    private readonly long[] _players = { Host, Anker, Bea };
    private readonly List<long> _repeated = new();

    [Fact]
    public void A_plan_the_host_buys_reaches_each_friend_once()
    {
        _everyone.Repeat(Host, _players, _repeated.Add);

        Assert.Equal(new[] { Anker, Bea }, _repeated);
    }

    [Fact]
    public void A_plan_a_seated_friend_buys_reaches_the_host_and_the_other_friend()
    {
        _everyone.Repeat(Anker, _players, _repeated.Add);

        Assert.Equal(new[] { Host, Bea }, _repeated);
    }

    [Fact]
    public void Something_that_happened_to_no_player_is_not_repeated()
    {
        _everyone.Repeat(Zombie, _players, _repeated.Add);

        Assert.Empty(_repeated);
    }

    [Fact]
    public void A_repeat_that_runs_the_game_again_does_not_start_another_round()
    {
        _everyone.Repeat(Host, _players, other =>
        {
            _repeated.Add(other);
            _everyone.Repeat(other, _players, _repeated.Add);
        });

        Assert.Equal(new[] { Anker, Bea }, _repeated);
    }

    [Fact]
    public void A_failed_repeat_does_not_stop_the_next_one()
    {
        Assert.Throws<InvalidOperationException>(() => _everyone.Repeat(Host, _players, _ => throw new InvalidOperationException()));

        _everyone.Repeat(Host, _players, _repeated.Add);

        Assert.Equal(new[] { Anker, Bea }, _repeated);
    }
}
