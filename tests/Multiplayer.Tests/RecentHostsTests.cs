using System.Linq;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class RecentHostsTests
{
    [Fact]
    public void The_host_joined_last_is_at_the_top()
    {
        var hosts = RecentHosts.Add(new[] { new RecentHost("1.1.1.1:27960", "Ann") }, new RecentHost("2.2.2.2:27960", "Bo"));

        Assert.Equal(new[] { "2.2.2.2:27960", "1.1.1.1:27960" }, hosts.Select(host => host.Address));
    }

    [Fact]
    public void Joining_a_host_again_moves_it_up_with_its_new_name()
    {
        var hosts = new[] { new RecentHost("2.2.2.2:27960", "Bo"), new RecentHost("1.1.1.1:27960", "Ann") };

        var added = RecentHosts.Add(hosts, new RecentHost("1.1.1.1:27960", "Annie"));

        Assert.Equal(new[] { new RecentHost("1.1.1.1:27960", "Annie"), new RecentHost("2.2.2.2:27960", "Bo") }, added);
    }

    [Fact]
    public void Only_the_last_few_are_kept()
    {
        var hosts = Enumerable.Range(1, RecentHosts.Most).Select(i => new RecentHost($"10.0.0.{i}:27960", "")).ToList();

        var added = RecentHosts.Add(hosts, new RecentHost("10.0.0.99:27960", ""));

        Assert.Equal(RecentHosts.Most, added.Count);
        Assert.Equal("10.0.0.99:27960", added[0].Address);
        Assert.DoesNotContain(added, host => host.Address == $"10.0.0.{RecentHosts.Most}:27960");
    }

    [Fact]
    public void Forgetting_a_host_takes_out_only_that_one()
    {
        var hosts = new[] { new RecentHost("2.2.2.2:27960", "Bo"), new RecentHost("1.1.1.1:27960", "Ann") };

        Assert.Equal(new[] { new RecentHost("1.1.1.1:27960", "Ann") }, RecentHosts.Remove(hosts, "2.2.2.2:27960"));
    }

    [Fact]
    public void The_list_reads_back_the_same_from_its_file()
    {
        var hosts = new[] { RecentHost.Steam(76561198000000001, "Bo"), new RecentHost("1.1.1.1:27960", "Ann") };

        Assert.Equal(hosts, RecentHosts.Decode(RecentHosts.Encode(hosts)));
    }

    [Fact]
    public void A_name_with_a_tab_or_line_break_cannot_split_its_line()
    {
        var hosts = new[] { new RecentHost("1.1.1.1:27960", "A\tn\nn") };

        Assert.Equal(new[] { new RecentHost("1.1.1.1:27960", "A n n") }, RecentHosts.Decode(RecentHosts.Encode(hosts)));
    }

    [Fact]
    public void A_hand_edited_file_with_blank_lines_and_repeats_still_reads()
    {
        var hosts = RecentHosts.Decode("1.1.1.1:27960\tAnn\r\n\n  \n1.1.1.1:27960\tAgain\n2.2.2.2:27960\n");

        Assert.Equal(new[] { new RecentHost("1.1.1.1:27960", "Ann"), new RecentHost("2.2.2.2:27960", "") }, hosts);
    }

    // Two copies of the game on one PC: the other copy wrote Bo's host since this one read the file. Adding Ann's host
    // to the file as it is now keeps Bo's.
    [Fact]
    public void Adding_to_the_file_another_copy_wrote_keeps_its_hosts()
    {
        var written = RecentHosts.Encode(new[] { new RecentHost("2.2.2.2:27960", "Bo"), new RecentHost("1.1.1.1:27960", "Ann") });

        var added = RecentHosts.Add(RecentHosts.Decode(written), new RecentHost("3.3.3.3:27960", "Cy"));

        Assert.Equal(new[] { "3.3.3.3:27960", "2.2.2.2:27960", "1.1.1.1:27960" }, added.Select(host => host.Address));
    }

    [Fact]
    public void A_host_joined_over_Steam_knows_its_Steam_id()
    {
        Assert.Equal(76561198000000001UL, RecentHost.Steam(76561198000000001, "Bo").SteamPlayer);
        Assert.Null(new RecentHost("1.1.1.1:27960", "Ann").SteamPlayer);
        Assert.Null(new RecentHost("steam:abc", "Ann").SteamPlayer);
        Assert.Null(new RecentHost("steam:0", "Ann").SteamPlayer);
    }
}
