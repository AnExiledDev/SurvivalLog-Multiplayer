namespace Multiplayer.Core;

/// <summary>
/// When the host's world may stop for a screen. Alone, the host's game stops for screens the way it always has. With
/// friends playing, a screen or popup only one player sees leaves the world running, or every other player freezes
/// until it closes, and a friend's close never reaches the host to start it again. The end of day log and the end of the
/// run still stop it, because every player sees those.
/// </summary>
public static class WorldPause
{
    public static bool Allows(bool hasFriends, bool isDayEnding, bool isRunOver) => !hasFriends || isDayEnding || isRunOver;
}
