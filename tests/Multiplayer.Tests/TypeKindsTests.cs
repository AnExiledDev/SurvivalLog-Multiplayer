using Multiplayer.Adapters;
using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class TypeKindsTests
{
    [Theory]
    [InlineData(Il2CppApi.TypeString)]
    [InlineData(Il2CppApi.TypeClass)]
    [InlineData(Il2CppApi.TypeObject)]
    [InlineData(Il2CppApi.TypeArray)]
    [InlineData(Il2CppApi.TypeMultiArray)]
    public void An_object_or_array_goes_to_the_method_as_the_object_itself(int kind)
    {
        // A T[,] held as struct bytes would send garbage, and the method would get a pointer to a stack slot.
        Assert.Equal(ValueHolding.Reference, TypeKinds.HoldingOf(kind, isByRef: false, isValueClass: false));
    }

    [Theory]
    [InlineData(Il2CppApi.TypePointer)]
    [InlineData(Il2CppApi.TypeFunctionPointer)]
    public void A_raw_pointer_is_refused_since_it_points_into_this_copy_s_memory(int kind)
    {
        Assert.Equal(ValueHolding.Refused, TypeKinds.HoldingOf(kind, isByRef: false, isValueClass: false));
        Assert.Equal(ValueHolding.Refused, TypeKinds.HoldingOf(kind, isByRef: false, isValueClass: true));
    }

    [Theory]
    [InlineData(Il2CppApi.TypeVoid)]
    [InlineData(Il2CppApi.TypeVar)]
    [InlineData(Il2CppApi.TypeMethodVar)]
    [InlineData(0x16)]
    [InlineData(0x55)]
    public void A_kind_the_mod_does_not_know_is_refused(int kind)
    {
        Assert.Equal(ValueHolding.Refused, TypeKinds.HoldingOf(kind, isByRef: false, isValueClass: false));
    }

    [Theory]
    [InlineData(Il2CppApi.TypeBoolean)]
    [InlineData(Il2CppApi.TypeChar)]
    [InlineData(Il2CppApi.TypeI4)]
    [InlineData(Il2CppApi.TypeU8)]
    [InlineData(Il2CppApi.TypeR4)]
    [InlineData(Il2CppApi.TypeR8)]
    [InlineData(Il2CppApi.TypeI)]
    [InlineData(Il2CppApi.TypeU)]
    public void A_number_is_held_as_its_own_bytes_unless_it_is_passed_by_ref(int kind)
    {
        Assert.Equal(ValueHolding.Inline, TypeKinds.HoldingOf(kind, isByRef: false, isValueClass: false));
        Assert.Equal(ValueHolding.Reference, TypeKinds.HoldingOf(kind, isByRef: true, isValueClass: false));
    }

    [Fact]
    public void A_struct_is_held_as_its_own_bytes()
    {
        Assert.Equal(ValueHolding.Inline, TypeKinds.HoldingOf(Il2CppApi.TypeValueType, isByRef: false, isValueClass: true));
    }

    [Fact]
    public void A_generic_type_follows_its_class()
    {
        Assert.Equal(ValueHolding.Inline, TypeKinds.HoldingOf(Il2CppApi.TypeGenericInst, isByRef: false, isValueClass: true));
        Assert.Equal(ValueHolding.Reference, TypeKinds.HoldingOf(Il2CppApi.TypeGenericInst, isByRef: false, isValueClass: false));
    }

    [Fact]
    public void The_kind_numbers_match_the_ones_the_runtime_calls_use()
    {
        Assert.Equal(Il2CppApi.TypeBoolean, TypeKinds.Boolean);
        Assert.Equal(Il2CppApi.TypeR8, TypeKinds.R8);
        Assert.Equal(Il2CppApi.TypeString, TypeKinds.String);
        Assert.Equal(Il2CppApi.TypePointer, TypeKinds.Pointer);
        Assert.Equal(Il2CppApi.TypeValueType, TypeKinds.ValueType);
        Assert.Equal(Il2CppApi.TypeClass, TypeKinds.Class);
        Assert.Equal(Il2CppApi.TypeMultiArray, TypeKinds.MultiArray);
        Assert.Equal(Il2CppApi.TypeGenericInst, TypeKinds.GenericInst);
        Assert.Equal(Il2CppApi.TypeI, TypeKinds.I);
        Assert.Equal(Il2CppApi.TypeU, TypeKinds.U);
        Assert.Equal(Il2CppApi.TypeFunctionPointer, TypeKinds.FunctionPointer);
        Assert.Equal(Il2CppApi.TypeObject, TypeKinds.Object);
        Assert.Equal(Il2CppApi.TypeArray, TypeKinds.Array);
    }

    [Fact]
    public void The_runtime_numbers_are_the_ones_in_the_game_s_header()
    {
        // From the game's il2cpp.h, Il2CppTypeEnum.
        Assert.Equal(0x0f, Il2CppApi.TypePointer);
        Assert.Equal(0x14, Il2CppApi.TypeMultiArray);
        Assert.Equal(0x1b, Il2CppApi.TypeFunctionPointer);
        Assert.Equal(0x1d, Il2CppApi.TypeArray);
    }
}
