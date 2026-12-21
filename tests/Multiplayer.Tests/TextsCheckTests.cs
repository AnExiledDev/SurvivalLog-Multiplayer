using System.Linq;
using ExiledToolkit.Kit;
using Xunit;

namespace Multiplayer.Tests;

public class TextsCheckTests
{
    [Fact]
    public void Every_line_has_both_languages_and_matching_slots()
    {
        var texts = typeof(TextsCheckTests).Assembly.GetTypes()
            .Where(type => type.IsAbstract && type.IsSealed && !type.IsNested && type.Name.EndsWith("Texts") && type.Namespace is { } space && space.EndsWith(".Core") && !space.StartsWith("ExiledToolkit"))
            .ToArray();

        Assert.NotEmpty(texts);
        var problems = TextsCheck.Problems(texts);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    // The host rounds the wait up, so near the end of a lockout a friend is told to wait 1 second.
    [Fact]
    public void A_one_second_wait_says_second()
    {
        Assert.Equal("Too many wrong passwords. Wait 1 second, then join again with the host's password.", Multiplayer.Core.Texts.Ended.TooManyTries.Say(false, 1));
        Assert.Equal("Too many wrong passwords. Wait 25 seconds, then join again with the host's password.", Multiplayer.Core.Texts.Ended.TooManyTries.Say(false, 25));
    }
}
