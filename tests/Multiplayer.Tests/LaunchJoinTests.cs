using System.Linq;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class LaunchJoinTests
{
    private const ulong Host = 76561198000000001;

    [Fact]
    public void The_argument_Steam_is_given_reads_back_as_the_host()
    {
        var parts = LaunchJoin.Argument(Host).Split(' ');

        Assert.Equal(Host, LaunchJoin.Find(new[] { "SurvivalLog.exe" }.Concat(parts).ToArray()));
        Assert.Equal(Host, LaunchJoin.Find(new[] { "SurvivalLog.exe", LaunchJoin.Argument(Host) }));
    }

    [Theory]
    [InlineData("SurvivalLog.exe")]
    [InlineData("SurvivalLog.exe", "+sl_mp_join")]
    [InlineData("SurvivalLog.exe", "+sl_mp_join", "0")]
    [InlineData("SurvivalLog.exe", "+sl_mp_join", "bob")]
    [InlineData("SurvivalLog.exe", "+connect", "76561198000000001")]
    public void A_launch_without_a_good_host_joins_nothing(params string[] args)
    {
        Assert.Null(LaunchJoin.Find(args));
    }
}
