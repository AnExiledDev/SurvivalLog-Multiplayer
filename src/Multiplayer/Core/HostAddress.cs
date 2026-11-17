using System;
using System.Globalization;
using System.Linq;

namespace Multiplayer.Core;

/// <summary>
/// Where a host is, as a friend types or pastes it: "1.2.3.4:27960", "my-pc.lan", "[::1]:27960" or a bare IPv6
/// address. A missing port means the default one.
/// </summary>
public sealed record HostAddress(string Host, int Port)
{
    public const int LeastPort = 1024;
    public const int MostPort = 65535;

    /// <summary>The address in <paramref name="text"/>, or null when it isn't one.</summary>
    public static HostAddress? Parse(string? text, int defaultPort)
    {
        var trimmed = (text ?? "").Trim();

        if (trimmed.Length == 0 || trimmed.Any(char.IsWhiteSpace)) return null;

        string host;
        string? port;

        if (trimmed.StartsWith('['))
        {
            var close = trimmed.IndexOf(']');

            if (close < 0) return null;

            host = trimmed.Substring(1, close - 1);

            var rest = trimmed.Substring(close + 1);

            if (rest.Length == 0) port = null;
            else if (rest.StartsWith(':')) port = rest.Substring(1);
            else return null;

            if (!IsIPv6(host)) return null;
        }
        else if (trimmed.Count(c => c == ':') > 1)
        {
            // More than one colon and no brackets: a bare IPv6 address, which can't carry a port.
            if (!IsIPv6(trimmed)) return null;

            host = trimmed;
            port = null;
        }
        else
        {
            var colon = trimmed.IndexOf(':');

            host = colon < 0 ? trimmed : trimmed.Substring(0, colon);
            port = colon < 0 ? null : trimmed.Substring(colon + 1);

            if (!IsName(host)) return null;
        }

        if (port is null) return new HostAddress(host, defaultPort);

        var isNumber = int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var number);

        return isNumber && number is >= LeastPort and <= MostPort ? new HostAddress(host, number) : null;
    }

    /// <summary>How a friend would type it back in. IPv6 goes in brackets so the port can follow.</summary>
    public override string ToString() => Host.Contains(':') ? $"[{Host}]:{Port}" : $"{Host}:{Port}";

    /// <summary>A computer name or an IPv4 address: letters, digits, dots and hyphens.</summary>
    private static bool IsName(string host) =>
        host.Length is > 0 and <= 253 && host.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '-');

    private static bool IsIPv6(string host) =>
        host.Length > 1 && host.Contains(':') && host.All(c => c is (>= 'a' and <= 'f') or (>= 'A' and <= 'F') or (>= '0' and <= '9') or ':' or '.');
}
