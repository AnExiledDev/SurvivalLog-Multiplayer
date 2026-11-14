namespace Multiplayer.Core;

/// <summary>
/// Which character a friend plays, so the host and the friend look different: the Student, or the Wage Slave when the
/// host plays the Student. The ids are rows in Config_Player.
/// </summary>
public static class Characters
{
    public const int WageSlave = 1;
    public const int Student = 1002;

    public static int FriendFor(int hosts) => hosts == Student ? WageSlave : Student;
}
