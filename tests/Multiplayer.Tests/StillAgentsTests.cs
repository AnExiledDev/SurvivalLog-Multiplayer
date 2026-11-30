using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class StillAgentsTests
{
    private const long Zombie = 40;
    private const long Bed = 50;

    private readonly StillAgents _still = new();

    [Fact]
    public void A_new_agent_gets_looked_at()
    {
        _still.StartSearch();

        Assert.False(_still.IsKnown(Zombie));
    }

    [Fact]
    public void Furniture_is_looked_at_only_once()
    {
        _still.StartSearch();
        Assert.False(_still.IsKnown(Bed));
        _still.Add(Bed);
        _still.EndSearch();

        _still.StartSearch();
        Assert.True(_still.IsKnown(Bed));
        _still.EndSearch();

        _still.StartSearch();
        Assert.True(_still.IsKnown(Bed));
    }

    [Fact]
    public void Furniture_that_left_the_world_is_forgotten()
    {
        _still.StartSearch();
        _still.Add(Bed);
        _still.EndSearch();

        _still.StartSearch();
        _still.EndSearch();

        _still.StartSearch();
        Assert.False(_still.IsKnown(Bed));
    }
}
