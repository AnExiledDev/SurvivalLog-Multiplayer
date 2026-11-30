namespace Multiplayer.Core;

/// <summary>
/// A sent value as the number the game's field or argument wants. Each side reads a value with the type its own game
/// expects there, so a number sent as one kind can be written into another.
/// </summary>
public static class BusNumbers
{
    /// <summary>The value as a whole number, cut toward zero. Anything that isn't a number is 0.</summary>
    public static long Whole(BusValue value) => value switch
    {
        IntValue number => number.Value,
        FloatValue number => (long)number.Value,
        DoubleValue number => (long)number.Value,
        _ => 0,
    };

    /// <summary>
    /// The value as a double, with nothing lost. A float field takes it cut down to a float. Anything that isn't a
    /// number is 0.
    /// </summary>
    public static double Fraction(BusValue value) => value switch
    {
        DoubleValue number => number.Value,
        FloatValue number => number.Value,
        IntValue number => number.Value,
        _ => 0,
    };
}
