namespace Multiplayer.Core;

/// <summary>What a mod message may carry, checked before it is sent.</summary>
public static class ModLimits
{
    /// <summary>
    /// True when the other copy can read the message. A longer channel or a bigger body would arrive as a message it
    /// can't read, and enough of those get the sender sent away, so it is better never sent at all.
    /// </summary>
    public static bool Fits(string channel, int bodyBytes) =>
        channel.Length <= ModMessage.MostChannelChars && bodyBytes <= ModMessage.MostBodyBytes;
}
