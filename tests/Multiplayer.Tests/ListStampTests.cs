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
        _stamp.Searched(Agents, 7);

        Assert.False(_stamp.IsChanged(Agents, 7));
    }

    [Fact]
    public void An_agent_added_or_removed_brings_a_new_search()
    {
        _stamp.Searched(Agents, 7);

        Assert.True(_stamp.IsChanged(Agents, 8));
    }

    [Fact]
    public void A_new_list_after_loading_a_save_brings_a_new_search()
    {
        _stamp.Searched(Agents, 7);

        Assert.True(_stamp.IsChanged(NewAgents, 7));
    }

    [Fact]
    public void A_search_that_missed_an_agent_looks_again_next_time()
    {
        _stamp.Searched(Agents, 7);
        _stamp.Forget();

        Assert.True(_stamp.IsChanged(Agents, 7));
    }
}
