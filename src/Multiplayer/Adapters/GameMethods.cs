using System;
using System.Reflection;
using Il2CppInterop.Common;

namespace Multiplayer.Adapters;

/// <summary>Finds a game method by its name alone. The longer names Il2CppInterop makes for it can change in any game update.</summary>
internal static unsafe class GameMethods
{
    /// <summary>
    /// The game's record of a method, or zero when the class doesn't have exactly one method with that name.
    /// Pass the name with nameof, so a renamed method stops the build.
    /// </summary>
    public static nint MethodInfoOf(Type type, string method)
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        return type.GetMember(method, MemberTypes.Method, Declared) is [MethodInfo found]
            && Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(found)?.GetValue(null) is IntPtr info
                ? info
                : 0;
    }

    /// <summary>Where a game method's code starts, or zero when <see cref="MethodInfoOf"/> can't find the method.</summary>
    public static nint CodeOf(Type type, string method) => MethodInfoOf(type, method) is var info && info != 0 ? *(nint*)info : 0;
}
