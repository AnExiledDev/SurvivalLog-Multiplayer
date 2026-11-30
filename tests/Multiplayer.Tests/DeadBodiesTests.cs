using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class DeadBodiesTests
{
    private const long Anker = 2;
    private const long Bea = 3;

    private readonly DeadBodies _dead = new();

    [Fact]
    public void A_dead_character_stays_in_the_world_long_enough_to_be_seen_falling()
    {
        _dead.Died(Anker, now: 100);

        Assert.Empty(_dead.Due(100 + DeadBodies.StaySeconds - 0.1));
    }

    [Fact]
    public void A_dead_character_is_removed_once_after_the_wait()
    {
        _dead.Died(Anker, now: 100);

        Assert.Equal(new[] { Anker }, _dead.Due(100 + DeadBodies.StaySeconds));
        Assert.Empty(_dead.Due(200));
    }

    [Fact]
    public void Hearing_about_the_same_death_again_keeps_the_first_time()
    {
        _dead.Died(Anker, now: 100);
        _dead.Died(Anker, now: 103);

        Assert.Equal(new[] { Anker }, _dead.Due(100 + DeadBodies.StaySeconds));
    }

    [Fact]
    public void Each_death_has_its_own_wait()
    {
        _dead.Died(Anker, now: 100);
        _dead.Died(Bea, now: 103);

        Assert.Equal(new[] { Anker }, _dead.Due(100 + DeadBodies.StaySeconds));
        Assert.Equal(new[] { Bea }, _dead.Due(103 + DeadBodies.StaySeconds));
    }
}
