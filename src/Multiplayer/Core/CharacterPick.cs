namespace Multiplayer.Core;

/// <summary>Which character a friend who joins gets.</summary>
public enum CharacterPick : byte
{
    /// <summary>The one they played before in this run, back as they left it.</summary>
    Same,

    /// <summary>The one kept with the save under their name, or a new one when the save has none.</summary>
    FromSave,

    /// <summary>A new one next to the host.</summary>
    New,
}

public static class CharacterPicks
{
    /// <summary>
    /// A friend who played a character since the host loaded the run gets it back while it is alive and nobody else
    /// plays it. Otherwise they get a new one: a dead character can't do anything. A friend with no character yet in
    /// this run gets theirs from the save.
    /// </summary>
    public static CharacterPick For(bool hasPlayed, bool isInUse, bool isAlive) =>
        !hasPlayed ? CharacterPick.FromSave
        : isInUse || !isAlive ? CharacterPick.New
        : CharacterPick.Same;
}
