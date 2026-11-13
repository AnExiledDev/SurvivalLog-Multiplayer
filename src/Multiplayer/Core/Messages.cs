using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>
/// Everything players send each other. The host runs the real game and decides everything; a friend's copy shows what
/// the host sends and sends back what the friend asks for. Characters are named by their agent id in the host's world,
/// which a friend's copy shares because it loaded the host's save.
/// </summary>
public abstract record Message;

/// <summary>A friend asking to join. Its layout never changes, so a host on any version can read it and say why it refuses.</summary>
public sealed record Hello(string ModVersion, string GameBuild, string Name) : Message;

/// <summary>The host letting a friend in. The save follows in <see cref="SaveChunk"/>s; <paramref name="YourBody"/> is the friend's character in it.</summary>
public sealed record Welcome(long YourBody, int SaveLength, ulong SaveHash) : Message;

/// <summary>
/// The host turning a friend away. <paramref name="HostHas"/> is the host's mod version or game build when those differ,
/// so the friend can be told what to change. Its layout never changes, like <see cref="Hello"/>.
/// </summary>
public sealed record Refuse(RefuseReason Reason, string HostHas) : Message;

public enum RefuseReason : byte
{
    DifferentModVersion = 1,
    DifferentGameBuild = 2,
    Full = 3,
}

/// <summary>One piece of the host's save, starting <paramref name="Offset"/> bytes in. Pieces come in order.</summary>
public sealed record SaveChunk(int Offset, byte[] Bytes) : Message;

/// <summary>Where characters are at <paramref name="HostMs"/>, the host's clock in milliseconds since it started hosting.</summary>
public sealed record Poses(int HostMs, IReadOnlyList<AgentPose> Agents) : Message;

public readonly record struct AgentPose(long Agent, int Map, Pose Pose);

/// <summary>What the host's models were told to show (walking, animations, actions) at <paramref name="HostMs"/>.</summary>
public sealed record Shows(int HostMs, IReadOnlyList<ShowEvent> Events) : Message;

/// <summary>One character as the game saves it, for a friend's copy to load over its own.</summary>
public sealed record AgentBytes(long Agent, byte[] Save) : Message;

/// <summary>Something a friend did on a screen, as the name of the game's UI action and its JSON, for the host to run for them.</summary>
public sealed record Command(string Action, string Json) : Message;

public sealed record Ping(uint Stamp) : Message;

public sealed record Pong(uint Stamp) : Message;

/// <summary>Leaving: the friend quit, or the host stopped hosting.</summary>
public sealed record Bye : Message;

/// <summary>
/// One thing the host's logic told a character's model to show. These are the calls the Co-op Spike recorded and
/// played back; a friend's copy makes the same calls on its own models.
/// </summary>
public abstract record ShowEvent;

public sealed record MoveGear(long Agent, int Gear) : ShowEvent;

public sealed record TriggerState(long Agent, int State) : ShowEvent;

public sealed record SetState(long Agent, int State, bool IsOn) : ShowEvent;

public sealed record PlayState(long Agent, string Name) : ShowEvent;

public sealed record RestoreIdle(long Agent) : ShowEvent;

/// <summary>An action's animation starting. <paramref name="Target"/> is the agent it is done to, or null when it has none.</summary>
public sealed record StartAction(long Agent, long? Target, int ConfigId, long ActionId, Pose Spot) : ShowEvent;

public sealed record EndAction(long ActionId) : ShowEvent;

public sealed record BreakAction(long Agent, string ConfigName) : ShowEvent;
