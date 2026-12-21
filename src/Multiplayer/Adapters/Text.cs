using System.Collections.Generic;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;

namespace Multiplayer.Adapters;

/// <summary>Lines from <see cref="Core.Texts"/> in the game's language.</summary>
internal static class Text
{
    /// <summary>The line, with the slots filled in.</summary>
    public static string Say(Phrase phrase, params object[] args) => phrase.Say(GameLanguage.IsChinese(), args);

    /// <summary>Sentences one after another, skipping empty ones.</summary>
    public static string Sentences(params string[] sentences) => JoinTexts.Sentences(GameLanguage.IsChinese(), sentences);

    /// <summary>Items as one list, like "Rope, Canned food".</summary>
    public static string List(IEnumerable<string> items) => JoinTexts.List(GameLanguage.IsChinese(), items);
}
