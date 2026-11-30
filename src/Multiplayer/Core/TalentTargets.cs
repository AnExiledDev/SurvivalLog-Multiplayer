namespace Multiplayer.Core;

/// <summary>
/// Which character a talent bought or reset belongs to. The game tells only the host's character, and that character
/// changes its own talents. While a friend's character sits in the player's seat, the friend made the change, so it
/// goes to the friend's character.
/// </summary>
public static class TalentTargets
{
    /// <summary>
    /// The character that should take the change <paramref name="heard"/> was told about, or null when
    /// <paramref name="heard"/> takes it itself. <paramref name="seat"/> is the character in the player's seat, or zero.
    /// </summary>
    public static long? For(long heard, long seat, bool isSeatFriend) =>
        seat != 0 && isSeatFriend && seat != heard ? seat : null;
}
