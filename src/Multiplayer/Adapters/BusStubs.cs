// Made by tools/make_bus_stubs.py. Change the script and run it again rather than editing this file.
extern alias dotnet;

using System;

namespace Multiplayer.Adapters;

/// <summary>
/// Native entry points that stand in for a game event listener. Each copies the arguments the game passed into
/// 8-byte slots and hands them to <see cref="BusTap.Heard"/>; a float or a double keeps its bits.
/// </summary>
internal static unsafe class BusStubs
{
    public const int MostArgs = 8;

    /// <summary>Only the first 3 arguments can arrive in a float register.</summary>
    public const int RegisterArgs = 3;

    /// <summary>
    /// The entry point for a listener with <paramref name="count"/> arguments. Bit i of <paramref name="floats"/>
    /// is set when argument i is a float or a double; bits past the register arguments are ignored.
    /// </summary>
    public static nint For(int count, int floats)
    {
        if (count is < 0 or > MostArgs) throw new ArgumentOutOfRangeException(nameof(count), count, "listeners take at most 8 arguments");

        var registerFloats = floats & ((1 << Math.Min(count, RegisterArgs)) - 1);

        return (count, registerFloats) switch
        {
            (0, 0) => (nint)(delegate* unmanaged<nint, nint, void>)&Take0,
            (1, 0) => (nint)(delegate* unmanaged<nint, long, nint, void>)&Take1W,
            (1, 1) => (nint)(delegate* unmanaged<nint, double, nint, void>)&Take1F,
            (2, 0) => (nint)(delegate* unmanaged<nint, long, long, nint, void>)&Take2WW,
            (2, 1) => (nint)(delegate* unmanaged<nint, double, long, nint, void>)&Take2FW,
            (2, 2) => (nint)(delegate* unmanaged<nint, long, double, nint, void>)&Take2WF,
            (2, 3) => (nint)(delegate* unmanaged<nint, double, double, nint, void>)&Take2FF,
            (3, 0) => (nint)(delegate* unmanaged<nint, long, long, long, nint, void>)&Take3WWW,
            (3, 1) => (nint)(delegate* unmanaged<nint, double, long, long, nint, void>)&Take3FWW,
            (3, 2) => (nint)(delegate* unmanaged<nint, long, double, long, nint, void>)&Take3WFW,
            (3, 3) => (nint)(delegate* unmanaged<nint, double, double, long, nint, void>)&Take3FFW,
            (3, 4) => (nint)(delegate* unmanaged<nint, long, long, double, nint, void>)&Take3WWF,
            (3, 5) => (nint)(delegate* unmanaged<nint, double, long, double, nint, void>)&Take3FWF,
            (3, 6) => (nint)(delegate* unmanaged<nint, long, double, double, nint, void>)&Take3WFF,
            (3, 7) => (nint)(delegate* unmanaged<nint, double, double, double, nint, void>)&Take3FFF,
            (4, 0) => (nint)(delegate* unmanaged<nint, long, long, long, long, nint, void>)&Take4WWW,
            (4, 1) => (nint)(delegate* unmanaged<nint, double, long, long, long, nint, void>)&Take4FWW,
            (4, 2) => (nint)(delegate* unmanaged<nint, long, double, long, long, nint, void>)&Take4WFW,
            (4, 3) => (nint)(delegate* unmanaged<nint, double, double, long, long, nint, void>)&Take4FFW,
            (4, 4) => (nint)(delegate* unmanaged<nint, long, long, double, long, nint, void>)&Take4WWF,
            (4, 5) => (nint)(delegate* unmanaged<nint, double, long, double, long, nint, void>)&Take4FWF,
            (4, 6) => (nint)(delegate* unmanaged<nint, long, double, double, long, nint, void>)&Take4WFF,
            (4, 7) => (nint)(delegate* unmanaged<nint, double, double, double, long, nint, void>)&Take4FFF,
            (5, 0) => (nint)(delegate* unmanaged<nint, long, long, long, long, long, nint, void>)&Take5WWW,
            (5, 1) => (nint)(delegate* unmanaged<nint, double, long, long, long, long, nint, void>)&Take5FWW,
            (5, 2) => (nint)(delegate* unmanaged<nint, long, double, long, long, long, nint, void>)&Take5WFW,
            (5, 3) => (nint)(delegate* unmanaged<nint, double, double, long, long, long, nint, void>)&Take5FFW,
            (5, 4) => (nint)(delegate* unmanaged<nint, long, long, double, long, long, nint, void>)&Take5WWF,
            (5, 5) => (nint)(delegate* unmanaged<nint, double, long, double, long, long, nint, void>)&Take5FWF,
            (5, 6) => (nint)(delegate* unmanaged<nint, long, double, double, long, long, nint, void>)&Take5WFF,
            (5, 7) => (nint)(delegate* unmanaged<nint, double, double, double, long, long, nint, void>)&Take5FFF,
            (6, 0) => (nint)(delegate* unmanaged<nint, long, long, long, long, long, long, nint, void>)&Take6WWW,
            (6, 1) => (nint)(delegate* unmanaged<nint, double, long, long, long, long, long, nint, void>)&Take6FWW,
            (6, 2) => (nint)(delegate* unmanaged<nint, long, double, long, long, long, long, nint, void>)&Take6WFW,
            (6, 3) => (nint)(delegate* unmanaged<nint, double, double, long, long, long, long, nint, void>)&Take6FFW,
            (6, 4) => (nint)(delegate* unmanaged<nint, long, long, double, long, long, long, nint, void>)&Take6WWF,
            (6, 5) => (nint)(delegate* unmanaged<nint, double, long, double, long, long, long, nint, void>)&Take6FWF,
            (6, 6) => (nint)(delegate* unmanaged<nint, long, double, double, long, long, long, nint, void>)&Take6WFF,
            (6, 7) => (nint)(delegate* unmanaged<nint, double, double, double, long, long, long, nint, void>)&Take6FFF,
            (7, 0) => (nint)(delegate* unmanaged<nint, long, long, long, long, long, long, long, nint, void>)&Take7WWW,
            (7, 1) => (nint)(delegate* unmanaged<nint, double, long, long, long, long, long, long, nint, void>)&Take7FWW,
            (7, 2) => (nint)(delegate* unmanaged<nint, long, double, long, long, long, long, long, nint, void>)&Take7WFW,
            (7, 3) => (nint)(delegate* unmanaged<nint, double, double, long, long, long, long, long, nint, void>)&Take7FFW,
            (7, 4) => (nint)(delegate* unmanaged<nint, long, long, double, long, long, long, long, nint, void>)&Take7WWF,
            (7, 5) => (nint)(delegate* unmanaged<nint, double, long, double, long, long, long, long, nint, void>)&Take7FWF,
            (7, 6) => (nint)(delegate* unmanaged<nint, long, double, double, long, long, long, long, nint, void>)&Take7WFF,
            (7, 7) => (nint)(delegate* unmanaged<nint, double, double, double, long, long, long, long, nint, void>)&Take7FFF,
            (8, 0) => (nint)(delegate* unmanaged<nint, long, long, long, long, long, long, long, long, nint, void>)&Take8WWW,
            (8, 1) => (nint)(delegate* unmanaged<nint, double, long, long, long, long, long, long, long, nint, void>)&Take8FWW,
            (8, 2) => (nint)(delegate* unmanaged<nint, long, double, long, long, long, long, long, long, nint, void>)&Take8WFW,
            (8, 3) => (nint)(delegate* unmanaged<nint, double, double, long, long, long, long, long, long, nint, void>)&Take8FFW,
            (8, 4) => (nint)(delegate* unmanaged<nint, long, long, double, long, long, long, long, long, nint, void>)&Take8WWF,
            (8, 5) => (nint)(delegate* unmanaged<nint, double, long, double, long, long, long, long, long, nint, void>)&Take8FWF,
            (8, 6) => (nint)(delegate* unmanaged<nint, long, double, double, long, long, long, long, long, nint, void>)&Take8WFF,
            (8, 7) => (nint)(delegate* unmanaged<nint, double, double, double, long, long, long, long, long, nint, void>)&Take8FFF,
            _ => throw new ArgumentOutOfRangeException(nameof(floats), floats, "no entry point for this shape"),
        };
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take0(nint slot, nint method)
    {
        BusTap.Heard(slot, null, 0);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take1W(nint slot, long a1, nint method)
    {
        var args = stackalloc long[1];
        args[0] = a1;

        BusTap.Heard(slot, args, 1);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take1F(nint slot, double a1, nint method)
    {
        var args = stackalloc long[1];
        args[0] = BitConverter.DoubleToInt64Bits(a1);

        BusTap.Heard(slot, args, 1);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take2WW(nint slot, long a1, long a2, nint method)
    {
        var args = stackalloc long[2];
        args[0] = a1;
        args[1] = a2;

        BusTap.Heard(slot, args, 2);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take2FW(nint slot, double a1, long a2, nint method)
    {
        var args = stackalloc long[2];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;

        BusTap.Heard(slot, args, 2);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take2WF(nint slot, long a1, double a2, nint method)
    {
        var args = stackalloc long[2];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);

        BusTap.Heard(slot, args, 2);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take2FF(nint slot, double a1, double a2, nint method)
    {
        var args = stackalloc long[2];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);

        BusTap.Heard(slot, args, 2);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3WWW(nint slot, long a1, long a2, long a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3FWW(nint slot, double a1, long a2, long a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3WFW(nint slot, long a1, double a2, long a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3FFW(nint slot, double a1, double a2, long a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3WWF(nint slot, long a1, long a2, double a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3FWF(nint slot, double a1, long a2, double a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3WFF(nint slot, long a1, double a2, double a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take3FFF(nint slot, double a1, double a2, double a3, nint method)
    {
        var args = stackalloc long[3];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);

        BusTap.Heard(slot, args, 3);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4WWW(nint slot, long a1, long a2, long a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4FWW(nint slot, double a1, long a2, long a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4WFW(nint slot, long a1, double a2, long a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4FFW(nint slot, double a1, double a2, long a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4WWF(nint slot, long a1, long a2, double a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4FWF(nint slot, double a1, long a2, double a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4WFF(nint slot, long a1, double a2, double a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take4FFF(nint slot, double a1, double a2, double a3, long a4, nint method)
    {
        var args = stackalloc long[4];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;

        BusTap.Heard(slot, args, 4);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5WWW(nint slot, long a1, long a2, long a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5FWW(nint slot, double a1, long a2, long a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5WFW(nint slot, long a1, double a2, long a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5FFW(nint slot, double a1, double a2, long a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5WWF(nint slot, long a1, long a2, double a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5FWF(nint slot, double a1, long a2, double a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5WFF(nint slot, long a1, double a2, double a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take5FFF(nint slot, double a1, double a2, double a3, long a4, long a5, nint method)
    {
        var args = stackalloc long[5];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;

        BusTap.Heard(slot, args, 5);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6WWW(nint slot, long a1, long a2, long a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6FWW(nint slot, double a1, long a2, long a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6WFW(nint slot, long a1, double a2, long a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6FFW(nint slot, double a1, double a2, long a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6WWF(nint slot, long a1, long a2, double a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6FWF(nint slot, double a1, long a2, double a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6WFF(nint slot, long a1, double a2, double a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take6FFF(nint slot, double a1, double a2, double a3, long a4, long a5, long a6, nint method)
    {
        var args = stackalloc long[6];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;

        BusTap.Heard(slot, args, 6);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7WWW(nint slot, long a1, long a2, long a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7FWW(nint slot, double a1, long a2, long a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7WFW(nint slot, long a1, double a2, long a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7FFW(nint slot, double a1, double a2, long a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7WWF(nint slot, long a1, long a2, double a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7FWF(nint slot, double a1, long a2, double a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7WFF(nint slot, long a1, double a2, double a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take7FFF(nint slot, double a1, double a2, double a3, long a4, long a5, long a6, long a7, nint method)
    {
        var args = stackalloc long[7];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;

        BusTap.Heard(slot, args, 7);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8WWW(nint slot, long a1, long a2, long a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = a1;
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8FWW(nint slot, double a1, long a2, long a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8WFW(nint slot, long a1, double a2, long a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8FFW(nint slot, double a1, double a2, long a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = a3;
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8WWF(nint slot, long a1, long a2, double a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = a1;
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8FWF(nint slot, double a1, long a2, double a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = a2;
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8WFF(nint slot, long a1, double a2, double a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = a1;
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }

    [dotnet::System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Take8FFF(nint slot, double a1, double a2, double a3, long a4, long a5, long a6, long a7, long a8, nint method)
    {
        var args = stackalloc long[8];
        args[0] = BitConverter.DoubleToInt64Bits(a1);
        args[1] = BitConverter.DoubleToInt64Bits(a2);
        args[2] = BitConverter.DoubleToInt64Bits(a3);
        args[3] = a4;
        args[4] = a5;
        args[5] = a6;
        args[6] = a7;
        args[7] = a8;

        BusTap.Heard(slot, args, 8);
    }
}
