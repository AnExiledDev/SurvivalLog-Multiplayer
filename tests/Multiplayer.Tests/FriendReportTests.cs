using System.Collections.Generic;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class FriendReportTests
{
    private static readonly long[] NoOne = { };

    [Fact]
    public void The_first_line_comes_a_half_minute_after_the_first_call()
    {
        var report = new FriendReport();

        Assert.Null(report.Line(100, NoOne, _ => true, null));
        Assert.Null(report.Line(100 + FriendReport.EverySeconds - 0.1, NoOne, _ => true, null));
        Assert.NotNull(report.Line(100 + FriendReport.EverySeconds, NoOne, _ => true, null));
    }

    [Fact]
    public void A_line_counts_what_happened_since_the_last_one()
    {
        var report = Started();

        report.Played();
        report.Played();
        report.Skipped();
        report.ShowFailed();
        report.MoveFailed();
        report.Sent(3);
        report.Sent(1);
        report.ZombieMade();
        report.ZombieMade();
        report.ZombieMade();
        report.ZombieGone();
        report.ZombieFailed();
        report.ZombieFailed();

        var line = report.Line(FriendReport.EverySeconds, new long[] { 7, 8 }, _ => true, 0.004);

        Assert.Equal("Last 30 s: characters sent: 2, moving here: 2; animations played: 2, no model here: 1, failed: 1; moves failed: 1; orders sent: 4; zombies made: 3, gone: 1, failed: 2; round trip: 4 ms", line);
    }

    [Fact]
    public void The_counts_start_again_after_each_line()
    {
        var report = Started();

        report.Played();
        report.Sent(2);
        report.ZombieMade();
        report.ZombieGone();
        report.ZombieFailed();
        report.Line(FriendReport.EverySeconds, NoOne, _ => true, null);

        var line = report.Line(2 * FriendReport.EverySeconds, NoOne, _ => true, null);

        Assert.Contains("animations played: 0", line);
        Assert.Contains("orders sent: 0", line);
        Assert.Contains("zombies made: 0, gone: 0, failed: 0", line);
    }

    [Fact]
    public void The_characters_that_dont_move_here_are_named()
    {
        var report = Started();

        var line = report.Line(FriendReport.EverySeconds, new long[] { 30, 10, 20 }, agent => agent == 10, null);

        Assert.Contains("characters sent: 3, moving here: 1, not here: 2 (20, 30)", line);
    }

    [Fact]
    public void Only_the_first_few_missing_characters_are_named()
    {
        var report = Started();
        var heard = new List<long>();

        for (var agent = 1L; agent <= FriendReport.MostIdsNamed + 2; agent++) heard.Add(agent);

        var line = report.Line(FriendReport.EverySeconds, heard, _ => false, null);

        Assert.Contains("not here: 7 (1, 2, 3, 4, 5 and 2 more)", line);
    }

    [Fact]
    public void Before_any_ping_comes_back_it_says_so()
    {
        var line = Started().Line(FriendReport.EverySeconds, NoOne, _ => true, null);

        Assert.EndsWith("no round trip yet", line);
    }

    [Fact]
    public void A_late_line_says_how_long_it_covers()
    {
        var line = Started().Line(47.4, NoOne, _ => true, null);

        Assert.StartsWith("Last 47 s:", line);
    }

    /// <summary>A report whose wait started at zero.</summary>
    private static FriendReport Started()
    {
        var report = new FriendReport();

        report.Line(0, NoOne, _ => true, null);

        return report;
    }
}
