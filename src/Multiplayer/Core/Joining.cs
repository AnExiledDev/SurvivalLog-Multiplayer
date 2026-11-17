using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>The host's side of a friend joining: whether to let them in, and the save cut into pieces to send.</summary>
public static class Joining
{
    /// <summary>
    /// Small enough that position updates still get through between pieces, big enough that a save of a few hundred
    /// KB goes in a handful of messages.
    /// </summary>
    public const int ChunkBytes = 32 * 1024;

    /// <summary>Why the host turns <paramref name="hello"/> away, or null to let them in. Versions must match exactly.</summary>
    public static Refuse? Answer(Hello hello, string modVersion, string gameBuild, bool isPasswordWrong, bool isNameTaken, bool isFull)
    {
        if (hello.ModVersion != modVersion) return new Refuse(RefuseReason.DifferentModVersion, modVersion);
        if (hello.GameBuild != gameBuild) return new Refuse(RefuseReason.DifferentGameBuild, gameBuild);
        if (isPasswordWrong) return new Refuse(RefuseReason.WrongPassword, "");

        // Checked before Full: a friend coming back before their dropped connection timed out still fills a place,
        // and should hear to wait a moment, not that the game is full.
        if (isNameTaken) return new Refuse(RefuseReason.NameTaken, "");
        if (isFull) return new Refuse(RefuseReason.Full, "");

        return null;
    }

    /// <summary>
    /// True when a friend who typed <paramref name="given"/> may join a host whose password is <paramref name="password"/>.
    /// An empty password lets everyone in. Spaces around either one don't count, since they are easy to copy by mistake.
    /// </summary>
    public static bool IsPasswordRight(string password, string given) =>
        password.Trim().Length == 0 || string.Equals(password.Trim(), given.Trim(), StringComparison.Ordinal);

    public static IEnumerable<SaveChunk> Split(byte[] save, int chunkBytes = ChunkBytes)
    {
        if (chunkBytes < 1) throw new ArgumentOutOfRangeException(nameof(chunkBytes), chunkBytes, "a piece needs at least one byte");

        for (var offset = 0; offset < save.Length; offset += chunkBytes)
        {
            var length = Math.Min(chunkBytes, save.Length - offset);

            yield return new SaveChunk(offset, save.AsSpan(offset, length).ToArray());
        }
    }

    /// <summary>64-bit FNV-1a: fast and plenty to catch a save that arrived wrong. Not meant to stop anyone tampering.</summary>
    public static ulong Hash(ReadOnlySpan<byte> bytes)
    {
        var hash = 14695981039346656037UL;

        foreach (var value in bytes)
        {
            hash ^= value;
            hash *= 1099511628211UL;
        }

        return hash;
    }
}

/// <summary>What adding a piece of the save did.</summary>
public enum ChunkResult
{
    Added,
    Complete,
    OutOfOrder,
    PastTheEnd,
    WrongHash,
    AlreadyComplete,
}

/// <summary>
/// The friend's side of getting the host's save: the pieces put back together, checked against the length and hash in
/// <see cref="Welcome"/>. Pieces travel on one reliable channel, so they arrive in order, and one that doesn't means
/// the transfer broke.
/// </summary>
public sealed class SaveAssembly
{
    /// <summary>No save comes near this; a Welcome asking for more is broken.</summary>
    public const int MostBytes = 64 * 1024 * 1024;

    private readonly byte[] _save;
    private readonly ulong _hash;
    private int _received;
    private bool _isChecked;

    private SaveAssembly(int length, ulong hash)
    {
        _save = new byte[length];
        _hash = hash;
    }

    public int Received => _received;

    public int Length => _save.Length;

    /// <summary>How much has arrived, from 0 to 1.</summary>
    public float Part => (float)_received / _save.Length;

    public bool IsComplete => _isChecked;

    /// <summary>The assembly for the save a Welcome announced, or null when its length can't be right. No real save is empty.</summary>
    public static SaveAssembly? For(Welcome welcome)
    {
        if (welcome.SaveLength is < 1 or > MostBytes) return null;

        return new SaveAssembly(welcome.SaveLength, welcome.SaveHash);
    }

    public ChunkResult Add(SaveChunk chunk)
    {
        if (IsComplete) return ChunkResult.AlreadyComplete;
        if (chunk.Offset != _received) return ChunkResult.OutOfOrder;
        if (chunk.Bytes.Length > _save.Length - _received) return ChunkResult.PastTheEnd;

        chunk.Bytes.CopyTo(_save, _received);
        _received += chunk.Bytes.Length;

        if (_received < _save.Length) return ChunkResult.Added;
        if (Joining.Hash(_save) != _hash) return ChunkResult.WrongHash;

        _isChecked = true;
        return ChunkResult.Complete;
    }

    /// <summary>The whole save, once every piece arrived and the hash matched.</summary>
    public byte[]? Save => IsComplete ? _save : null;
}
