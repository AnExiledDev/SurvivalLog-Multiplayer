using System;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ListStampTests
{
    private static readonly IntPtr Agents = new(1000);
    private static readonly IntPtr NewAgents = new(2000);

    private readonly ListStamp _stamp = new();

    [Fact]
    public void A_list_never_searched_is_searched()
    {
        Assert.True(_stamp.IsChanged(Agents, 7));
    }

    [Fact]
    public void A_list_that_did_not_change_is_not_searched_again()
    {
        _stamp.Searched(Agents, 7, isMissed: false);

        Assert.False(_stamp.IsChanged(Agents, 7));
    }

    [Fact]
    public void An_agent_added_or_removed_brings_a_new_search()
    {
        _stamp.Searched(Agents, 7, isMissed: false);

        Assert.True(_stamp.IsChanged(Agents, 8));
    }

    [Fact]
    public void A_new_list_after_loading_a_save_brings_a_new_search()
    {
        _stamp.Searched(Agents, 7, isMissed: false);

        Assert.True(_stamp.IsChanged(NewAgents, 7));
    }

    [Fact]
    public void A_search_that_missed_an_agent_looks_again_next_time()
    {
        _stamp.Searched(Agents, 7, isMissed: true);

        Assert.True(_stamp.IsChanged(Agents, 7));
    }

    [Fact]
    public void A_missed_agent_that_turns_up_ends_the_extra_searches()
    {
        _stamp.Searched(Agents, 7, isMissed: true);
        _stamp.Searched(Agents, 7, isMissed: false);

        Assert.False(_stamp.IsChanged(Agents, 7));
    }

    [Fact]
    public void An_agent_that_is_never_ready_stops_the_searches_until_the_list_changes()
    {
        var searches = 0;

        while (_stamp.IsChanged(Agents, 7) && searches < 1000)
        {
            _stamp.Searched(Agents, 7, isMissed: true);
            searches++;
        }

        Assert.Equal(ListStamp.MostMisses, searches);
        Assert.True(_stamp.IsChanged(Agents, 8));
    }

    [Fact]
    public void A_changed_list_gets_its_own_tries()
    {
        for (var i = 0; i < ListStamp.MostMisses; i++) _stamp.Searched(Agents, 7, isMissed: true);

        _stamp.Searched(Agents, 8, isMissed: true);

        Assert.True(_stamp.IsChanged(Agents, 8));
    }
}
