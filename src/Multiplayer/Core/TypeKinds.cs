namespace Multiplayer.Core;

/// <summary>How a game value of one type is held while it is passed to a game method.</summary>
public enum ValueHolding
{
    /// <summary>The value's own bytes: a number or a struct. The method gets a pointer to them.</summary>
    Inline,

    /// <summary>A pointer to a game object, which the method gets as it is.</summary>
    Reference,

    /// <summary>
    /// A raw pointer, a function pointer or a kind the mod doesn't know. It points into this copy's memory, so it can't
    /// go to the other copy. It is held as a pointer that stays empty.
    /// </summary>
    Refused,
}

/// <summary>The type kinds the game runtime gives each type, and how a value of each kind is held.</summary>
public static class TypeKinds
{
    public const int Boolean = 0x02;
    public const int R8 = 0x0d;
    public const int String = 0x0e;
    public const int Pointer = 0x0f;
    public const int ValueType = 0x11;
    public const int Class = 0x12;
    public const int MultiArray = 0x14;
    public const int GenericInst = 0x15;
    public const int I = 0x18;
    public const int U = 0x19;
    public const int FunctionPointer = 0x1b;
    public const int Object = 0x1c;
    public const int Array = 0x1d;

    /// <param name="kind">The type's kind number.</param>
    /// <param name="isByRef">True for a ref or out argument.</param>
    /// <param name="isValueClass">True when the type's class is a struct. Only read for a generic type.</param>
    public static ValueHolding HoldingOf(int kind, bool isByRef, bool isValueClass) => kind switch
    {
        ValueType => ValueHolding.Inline,
        GenericInst => isValueClass ? ValueHolding.Inline : ValueHolding.Reference,
        String or Class or Object or Array or MultiArray => ValueHolding.Reference,

        // The numbers run from Boolean to R8, with I and U for the pointer-sized ones.
        >= Boolean and <= R8 or I or U => isByRef ? ValueHolding.Reference : ValueHolding.Inline,
        _ => ValueHolding.Refused,
    };
}
