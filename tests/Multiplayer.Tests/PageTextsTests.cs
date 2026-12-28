using System.Text.RegularExpressions;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// page.js reads every word by name from PageTexts. A name the plugin does not send shows on screen as the bare name,
/// so these check the two files agree.
/// </summary>
public class PageTextsTests
{
    private static readonly string Page = ReadPage();
    private static readonly HashSet<string> Lines = PageTexts.Lines.Select(line => line.Name).ToHashSet();
    private static readonly HashSet<string> Counts = PageTexts.Counts.Select(count => count.Name).ToHashSet();

    [Fact]
    public void Every_word_the_page_asks_for_by_name_is_sent()
    {
        var missing = LineNamesCalled().Where(name => !Lines.Contains(name))
            .Concat(CountNamesCalled().Where(name => !Counts.Contains(name)).Select(name => name + " (count)"))
            .Distinct()
            .ToArray();

        Assert.True(missing.Length == 0, "page.js asks for words PageTexts does not send: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_state_a_friend_s_bag_can_be_in_has_a_word()
    {
        // The page shows t(f.state), and the state is the enum name in lower case.
        var states = Enum.GetValues<BagFriendState>().Select(state => state.ToString().ToLowerInvariant());

        Assert.All(states, state => Assert.Contains(state, Lines));
    }

    [Fact]
    public void Every_word_sent_is_one_the_page_uses()
    {
        var used = LineNamesCalled().Concat(CountNamesCalled()).ToHashSet();
        var unused = Lines.Concat(Counts).Where(name => !used.Contains(name) && !IsBagState(name)).ToArray();

        Assert.True(unused.Length == 0, "PageTexts sends words page.js never shows: " + string.Join(", ", unused));
    }

    [Fact]
    public void A_count_line_has_the_count_in_both_forms_of_both_languages()
    {
        Assert.All(PageTexts.Counts, count =>
        {
            Assert.Contains("{0}", count.Counted.One.En);
            Assert.Contains("{0}", count.Counted.One.Zh);
            Assert.Contains("{0}", count.Counted.Many.En);
            Assert.Contains("{0}", count.Counted.Many.Zh);
        });
    }

    // t('name'), t(isX ? 'a' : 'b'), word(node, 'name'), field('box', 'name', { hint: 'name' }) and the tab titles, which
    // the page looks up as t(TABS[id][0]) and t(TABS[id][1]).
    private static IEnumerable<string> LineNamesCalled() =>
        Matches(@"\bt\('(\w+)'\s*[,)]")
            .Concat(Regex.Matches(Page, @"\bt\([\w.]+ \? '(\w+)' : '(\w+)'\)").SelectMany(m => new[] { m.Groups[1].Value, m.Groups[2].Value }))
            .Concat(Matches(@"\bword\((?:act\()?(?:el\([^()]*\)|\w+), '(\w+)'"))
            .Concat(Matches(@"\bfield\('\w+', '(\w+)'"))
            .Concat(Matches(@"\bhint: '(\w+)'"))
            .Concat(Regex.Matches(Page, @"\w+: \['(tab\w+)', '(sub\w+)'\]").SelectMany(m => new[] { m.Groups[1].Value, m.Groups[2].Value }));

    private static IEnumerable<string> CountNamesCalled() => Matches(@"\bcounted\('(\w+)'\s*[,)]");

    private static bool IsBagState(string name) => Enum.GetNames<BagFriendState>().Any(state => state.ToLowerInvariant() == name);

    private static IEnumerable<string> Matches(string pattern) => Regex.Matches(Page, pattern).Select(m => m.Groups[1].Value);

    private static string ReadPage()
    {
        using var stream = typeof(PageTextsTests).Assembly.GetManifestResourceStream("Multiplayer.page.js")!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
