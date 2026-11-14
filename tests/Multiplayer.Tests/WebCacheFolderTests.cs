using System.IO;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

/// <summary>
/// Two copies of the game on one PC can't share a Chromium folder: the second copy's Chromium quits at once and that
/// copy has no menus. A copy that runs alone must keep the usual folder, so nothing changes for a normal player.
/// </summary>
public class WebCacheFolderTests
{
    private static readonly string Root = Path.Combine("data", "Vuplex.WebView");
    private static readonly string Usual = Path.Combine(Root, "chromium-cache");

    private static string Numbered(int number) => Path.Combine(Root, $"chromium-cache-{number}");

    [Fact]
    public void A_copy_running_alone_keeps_the_usual_folder()
    {
        Assert.False(WebCacheFolder.NeedsOwn(Root, anotherCopyRuns: false, inUse: _ => false));
    }

    [Fact]
    public void A_second_copy_needs_its_own_folder_even_before_the_first_copy_starts_Chromium()
    {
        Assert.True(WebCacheFolder.NeedsOwn(Root, anotherCopyRuns: true, inUse: _ => false));
    }

    [Fact]
    public void A_held_usual_folder_needs_another_even_with_no_other_copy_running()
    {
        Assert.True(WebCacheFolder.NeedsOwn(Root, anotherCopyRuns: false, inUse: folder => folder == Usual));
    }

    [Fact]
    public void The_first_free_numbered_folder_is_2()
    {
        Assert.Equal(Numbered(2), WebCacheFolder.FreeNumbered(Root, _ => false));
    }

    [Fact]
    public void Held_numbered_folders_are_skipped()
    {
        var held = new[] { Numbered(2), Numbered(3) };

        Assert.Equal(Numbered(4), WebCacheFolder.FreeNumbered(Root, folder => System.Array.IndexOf(held, folder) >= 0));
    }

    [Fact]
    public void The_usual_folder_is_never_handed_out_as_a_numbered_one()
    {
        Assert.Null(WebCacheFolder.FreeNumbered(Root, folder => folder != Usual));
    }

    [Fact]
    public void Every_numbered_folder_held_gives_none()
    {
        Assert.Null(WebCacheFolder.FreeNumbered(Root, _ => true));
    }
}
