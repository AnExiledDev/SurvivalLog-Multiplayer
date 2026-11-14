using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>A friend's clicks name agents by their local ids, and the host's poses by the host's, so both ways must agree.</summary>
public class IdTableTests
{
    private const long HostAnn = 12884947156;
    private const long LocalAnn = 12884950000;
    private const long HostBench = 12884947300;
    private const long LocalBench = 12884950100;

    [Fact]
    public void A_pair_reads_both_ways()
    {
        var ids = new IdTable();

        ids.Add(HostAnn, LocalAnn);

        Assert.Equal(LocalAnn, ids.Local(HostAnn));
        Assert.Equal(HostAnn, ids.Host(LocalAnn));
    }

    [Fact]
    public void An_unknown_id_has_no_partner()
    {
        var ids = new IdTable();

        ids.Add(HostAnn, LocalAnn);

        Assert.Null(ids.Local(HostBench));
        Assert.Null(ids.Host(LocalBench));
    }

    [Fact]
    public void Remaking_a_character_points_the_host_id_at_the_new_local_one_and_forgets_the_old()
    {
        var ids = new IdTable();
        const long remade = LocalAnn + 500;

        ids.Add(HostAnn, LocalAnn);
        ids.Add(HostAnn, remade);

        Assert.Equal(remade, ids.Local(HostAnn));
        Assert.Equal(HostAnn, ids.Host(remade));
        Assert.Null(ids.Host(LocalAnn));
        Assert.Equal(1, ids.Count);
    }

    [Fact]
    public void A_local_id_given_to_another_host_id_leaves_the_first_one_without_a_partner()
    {
        var ids = new IdTable();

        ids.Add(HostAnn, LocalAnn);
        ids.Add(HostBench, LocalAnn);

        Assert.Null(ids.Local(HostAnn));
        Assert.Equal(HostBench, ids.Host(LocalAnn));
    }

    [Fact]
    public void Clearing_forgets_everything()
    {
        var ids = new IdTable();

        ids.Add(HostAnn, LocalAnn);
        ids.Clear();

        Assert.Null(ids.Local(HostAnn));
        Assert.Equal(0, ids.Count);
    }
}
