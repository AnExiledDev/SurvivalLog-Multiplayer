namespace Multiplayer.Core;

/// <summary>Cutting text the player typed down to a length the wire takes.</summary>
public static class ShortText
{
    /// <summary>
    /// <paramref name="text"/> cut to at most <paramref name="most"/> chars. An emoji is two chars, and a cut between
    /// them leaves half of one, which turns into a different char when it is sent. So a cut that would split one drops
    /// the whole emoji, and the name stays the same on both ends.
    /// </summary>
    public static string Cut(string text, int most)
    {
        if (text.Length <= most) return text;

        var length = most > 0 && char.IsHighSurrogate(text[most - 1]) ? most - 1 : most;

        return text.Substring(0, length);
    }
}
