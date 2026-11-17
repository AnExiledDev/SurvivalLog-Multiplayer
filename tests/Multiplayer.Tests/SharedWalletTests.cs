using System;
using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class SharedWalletTests
{
    private const long Host = 1;
    private const long Anker = 2;
    private const long Bea = 3;
    private const long Zombie = 40;

    private readonly SharedWallet _wallet = new();
    private readonly long[] _players = { Host, Anker, Bea };
    private readonly List<long> _given = new();

    [Fact]
    public void A_loan_a_friend_takes_lands_on_the_host_and_every_other_friend()
    {
        _wallet.Spread(Anker, _players, _given.Add);

        Assert.Equal(new[] { Host, Bea }, _given);
    }

    [Fact]
    public void Gold_the_host_earns_reaches_every_friend()
    {
        _wallet.Spread(Host, _players, _given.Add);

        Assert.Equal(new[] { Anker, Bea }, _given);
    }

    [Fact]
    public void Gold_on_a_character_that_is_no_player_stays_where_it_is()
    {
        _wallet.Spread(Zombie, _players, _given.Add);

        Assert.Empty(_given);
    }

    [Fact]
    public void Setting_the_others_to_the_new_total_does_not_start_another_round()
    {
        _wallet.Spread(Anker, _players, other =>
        {
            _given.Add(other);
            _wallet.Spread(other, _players, _given.Add);
        });

        Assert.Equal(new[] { Host, Bea }, _given);
    }

    [Fact]
    public void A_failed_copy_does_not_stop_the_next_change_from_spreading()
    {
        Assert.Throws<InvalidOperationException>(() => _wallet.Spread(Anker, _players, _ => throw new InvalidOperationException()));

        _wallet.Spread(Host, _players, _given.Add);

        Assert.Equal(new[] { Anker, Bea }, _given);
    }

    [Fact]
    public void With_no_friends_in_the_host_gold_goes_nowhere_else()
    {
        _wallet.Spread(Host, new[] { Host }, _given.Add);

        Assert.Empty(_given);
    }
}
