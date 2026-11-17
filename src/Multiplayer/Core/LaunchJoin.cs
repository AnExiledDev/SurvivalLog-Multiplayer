using System;
using System.Globalization;

namespace Multiplayer.Core;

/// <summary>
/// What Steam starts the game with when a friend accepts an invite or clicks Join Game: the host's Steam id after a
/// word only this mod uses.
/// </summary>
public static class LaunchJoin
{
    public const string Word = "+sl_mp_join";

    public static string Argument(ulong host) => Word + " " + host.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The host to join from the game's command line, or null when it has none. Steam may pass the word and the id as
    /// two arguments or as one with a space in it, so both read.
    /// </summary>
    public static ulong? Find(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i].Trim();

            if (arg == Word && i + 1 < args.Length) return Host(args[i + 1]);
            if (arg.StartsWith(Word + " ", StringComparison.Ordinal)) return Host(arg.Substring(Word.Length));
        }

        return null;
    }

    private static ulong? Host(string text) =>
        ulong.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var host) && host != 0 ? host : null;
}
