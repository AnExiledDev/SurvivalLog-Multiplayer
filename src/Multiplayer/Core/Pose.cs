using System;

namespace Multiplayer.Core;

/// <summary>Where a character stands and which way it faces, as a position and a rotation.</summary>
public readonly record struct Pose(float X, float Y, float Z, float Qx, float Qy, float Qz, float Qw)
{
    public static readonly Pose Origin = new(0, 0, 0, 0, 0, 0, 1);

    public float MetersTo(Pose other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;
        var dz = Z - other.Z;

        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>The pose a given part of the way from <paramref name="from"/> to <paramref name="to"/>. The turn takes the short way round.</summary>
    public static Pose Between(Pose from, Pose to, float part)
    {
        var dot = from.Qx * to.Qx + from.Qy * to.Qy + from.Qz * to.Qz + from.Qw * to.Qw;
        var sign = dot < 0 ? -1f : 1f;
        var qx = Lerp(from.Qx, to.Qx * sign, part);
        var qy = Lerp(from.Qy, to.Qy * sign, part);
        var qz = Lerp(from.Qz, to.Qz * sign, part);
        var qw = Lerp(from.Qw, to.Qw * sign, part);
        var size = MathF.Sqrt(qx * qx + qy * qy + qz * qz + qw * qw);

        if (size < 1e-6f) (qx, qy, qz, qw, size) = (to.Qx, to.Qy, to.Qz, to.Qw, 1f);

        return new Pose(Lerp(from.X, to.X, part), Lerp(from.Y, to.Y, part), Lerp(from.Z, to.Z, part), qx / size, qy / size, qz / size, qw / size);
    }

    public void Write(WireWriter wire)
    {
        wire.Float(X);
        wire.Float(Y);
        wire.Float(Z);
        wire.Float(Qx);
        wire.Float(Qy);
        wire.Float(Qz);
        wire.Float(Qw);
    }

    public static Pose Read(WireReader wire) => new(wire.Float(), wire.Float(), wire.Float(), wire.Float(), wire.Float(), wire.Float(), wire.Float());

    public const int Bytes = 28;

    private static float Lerp(float from, float to, float part) => from + (to - from) * part;
}
