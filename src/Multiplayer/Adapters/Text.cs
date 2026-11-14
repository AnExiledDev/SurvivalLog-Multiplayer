using ExiledToolkit.Game;

namespace Multiplayer.Adapters;

/// <summary>Player text in the game's language: English, or Simplified Chinese when the game is set to it.</summary>
internal static class Text
{
    public static string T(string english, string chinese) => GameLanguage.IsChinese() ? chinese : english;
}
