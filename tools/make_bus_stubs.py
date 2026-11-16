#!/usr/bin/env python3
"""Writes src/Multiplayer/Adapters/BusStubs.cs: one native entry point for each way a game event listener takes its arguments.

The game calls a listener as listener(code, a1..an, method) with the Windows x64 calling convention. The first three
arguments after the code arrive in a float register when they are a float or a double, and in a whole-number register
otherwise; the rest arrive on the stack as 8-byte slots. So a listener with n arguments has one of 2^min(n, 3) shapes.

Run: python3 -I tools/make_bus_stubs.py > src/Multiplayer/Adapters/BusStubs.cs
"""
import sys

MOST_ARGS = 8
REGISTER_ARGS = 3


def shapes():
    for count in range(MOST_ARGS + 1):
        for floats in range(1 << min(count, REGISTER_ARGS)):
            yield count, floats


def name(count, floats):
    if count == 0:
        return "Take0"

    letters = "".join("F" if floats >> i & 1 else "W" for i in range(min(count, REGISTER_ARGS)))

    return f"Take{count}{letters}"


def is_float(floats, i):
    return i < REGISTER_ARGS and floats >> i & 1


def stub(count, floats):
    params = ["nint slot"]
    params += [f"{'double' if is_float(floats, i) else 'long'} a{i + 1}" for i in range(count)]
    params += ["nint method"]

    lines = ["    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]", f"    private static void {name(count, floats)}({', '.join(params)})", "    {"]

    if count == 0:
        lines.append("        BusTap.Heard(slot, null, 0);")
    else:
        lines.append(f"        var args = stackalloc long[{count}];")

        for i in range(count):
            value = f"BitConverter.DoubleToInt64Bits(a{i + 1})" if is_float(floats, i) else f"a{i + 1}"
            lines.append(f"        args[{i}] = {value};")

        lines.append("")
        lines.append(f"        BusTap.Heard(slot, args, {count});")

    lines.append("    }")

    return "\n".join(lines)


def pointer(count, floats):
    types = ["nint"] + ["double" if is_float(floats, i) else "long" for i in range(count)] + ["nint", "void"]

    return f"            ({count}, {floats}) => (nint)(delegate* unmanaged<{', '.join(types)}>)&{name(count, floats)},"


def main():
    out = [
        "// Made by tools/make_bus_stubs.py. Change the script and run it again rather than editing this file.",
        "extern alias dotnet;",
        "",
        "using System;",
        "",
        "namespace Multiplayer.Adapters;",
        "",
        "/// <summary>",
        "/// Native entry points that stand in for a game event listener. Each copies the arguments the game passed into",
        "/// 8-byte slots and hands them to <see cref=\"BusTap.Heard\"/>; a float or a double keeps its bits.",
        "/// </summary>",
        "internal static unsafe class BusStubs",
        "{",
        f"    public const int MostArgs = {MOST_ARGS};",
        "",
        f"    /// <summary>Only the first {REGISTER_ARGS} arguments can arrive in a float register.</summary>",
        f"    public const int RegisterArgs = {REGISTER_ARGS};",
        "",
        "    /// <summary>",
        "    /// The entry point for a listener with <paramref name=\"count\"/> arguments. Bit i of <paramref name=\"floats\"/>",
        "    /// is set when argument i is a float or a double; bits past the register arguments are ignored.",
        "    /// </summary>",
        "    public static nint For(int count, int floats)",
        "    {",
        "        if (count is < 0 or > MostArgs) throw new ArgumentOutOfRangeException(nameof(count), count, \"listeners take at most 8 arguments\");",
        "",
        "        var registerFloats = floats & ((1 << Math.Min(count, RegisterArgs)) - 1);",
        "",
        "        return (count, registerFloats) switch",
        "        {",
    ]

    out += [pointer(count, floats) for count, floats in shapes()]
    out += [
        "            _ => throw new ArgumentOutOfRangeException(nameof(floats), floats, \"no entry point for this shape\"),",
        "        };",
        "    }",
    ]

    for count, floats in shapes():
        out.append("")
        out.append(stub(count, floats))

    out.append("}")
    print("\n".join(out))
    print(f"// {sum(1 for _ in shapes())} shapes", file=sys.stderr)


if __name__ == "__main__":
    sys.exit(main())
