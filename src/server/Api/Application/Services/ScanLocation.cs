using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Reconmap.Api.Application.Services;

/// <summary>An inclusive range of IP addresses; a single address starts and ends at itself.</summary>
public readonly partial record struct IpRange(bool IsV6, UInt128 Start, UInt128 End)
{
    public UInt128 Size => End - Start;

    public bool Contains(IpRange other) => IsV6 == other.IsV6 && Start <= other.Start && End >= other.End;

    public bool Overlaps(IpRange other) => IsV6 == other.IsV6 && Start <= other.End && End >= other.Start;

    [GeneratedRegex(@"^(?:\d{1,3}(?:-\d{1,3})?|\*)(?:,\d{1,3}(?:-\d{1,3})?)*$")]
    private static partial Regex OctetRegex();

    /// <summary>
    /// Reads an address, a CIDR block, a range between two addresses, or Nmap's octet ranges (10.0.0-3.1,5, 10.0.0.*).
    /// Octet ranges become the smallest continuous range that holds all of them.
    /// </summary>
    public static IpRange? Parse(string text)
    {
        var slash = text.IndexOf('/');
        var address = slash < 0 ? text : text[..slash];

        IpRange? range;
        if (address.Contains(':'))
            range = IPAddress.TryParse(address, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6
                ? Single(ip)
                : null;
        else
            range = ParseV4(address);

        if (range == null && slash < 0 && text.Split('-') is [var first, var last] &&
            Parse(first) is { Size: var a } start && Parse(last) is { Size: var b } end &&
            a == 0 && b == 0 && start.IsV6 == end.IsV6 && start.Start <= end.Start)
            return start with { End = end.End };

        if (range is not { } parsed || slash < 0) return range;

        var bits = parsed.IsV6 ? 128 : 32;
        if (!int.TryParse(text[(slash + 1)..], out var prefix) || prefix < 0 || prefix > bits) return null;
        var hostMask = prefix == 0 && bits == 128 ? UInt128.MaxValue : (UInt128.One << (bits - prefix)) - 1;
        return parsed with { Start = parsed.Start & ~hostMask, End = parsed.End | hostMask };
    }

    private static IpRange Single(IPAddress ip)
    {
        var value = UInt128.Zero;
        foreach (var part in ip.GetAddressBytes()) value = (value << 8) | part;
        return new IpRange(true, value, value);
    }

    private static IpRange? ParseV4(string text)
    {
        var octets = text.Split('.');
        if (octets.Length != 4) return null;

        UInt128 start = 0, end = 0;
        foreach (var octet in octets)
        {
            if (!OctetRegex().IsMatch(octet)) return null;
            var numbers = octet == "*" ? [0, 255] : octet.Split(',', '-').Where(n => n != "*").Select(int.Parse).ToArray();
            if (numbers.Max() > 255) return null;
            start = (start << 8) | (UInt128)numbers.Min();
            end = (end << 8) | (UInt128)numbers.Max();
        }

        return new IpRange(false, start, end);
    }
}

/// <summary>
/// Where an asset or a scan target is: a host (name, address or address range), optionally narrowed to a port and a path.
/// Text that is none of these is kept whole as the host, so it only matches itself.
/// </summary>
public sealed partial record ScanLocation(string Host, IpRange? Range, int? Port, string? Path)
{
    [GeneratedRegex(@"^(?<host>\[[0-9a-fA-F:.]+\]|[\w.*-]+)(?::(?<port>\d{1,5}))?(?<path>/.*)?$")]
    private static partial Regex HostRegex();

    public static ScanLocation Parse(string text)
    {
        text = text.Trim();
        if (IpRange.Parse(text) is { } range) return new ScanLocation(text, range, null, null);

        if (text.Contains("://") && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Host.Length > 0)
            return Create(uri.Host, uri.Port > 0 ? uri.Port : null, uri.AbsolutePath);

        var match = HostRegex().Match(text);
        if (!match.Success) return new ScanLocation(text.ToLowerInvariant(), null, null, null);
        return Create(match.Groups["host"].Value,
            match.Groups["port"].Success ? int.Parse(match.Groups["port"].Value) : null,
            match.Groups["path"].Success ? match.Groups["path"].Value : null);
    }

    private static ScanLocation Create(string host, int? port, string? path)
    {
        host = host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
        return new ScanLocation(host, IpRange.Parse(host), port, path);
    }

    /// <summary>True when everything at <paramref name="other"/> is also inside this location.</summary>
    public bool Covers(ScanLocation other)
    {
        var sameHost = Range is { } range && other.Range is { } otherRange ? range.Contains(otherRange) : Host == other.Host;
        // "example.com/admin" names no port, so it may be any of them.
        var samePort = Port == null || Port == other.Port || (other.Port == null && other.Path != null);
        return sameHost && samePort && (Path == null || (other.Path != null && IsUnder(other.Path, Path)));
    }

    public static bool IsUnder(string path, string parent)
    {
        parent = parent.TrimEnd('/');
        return path.StartsWith(parent, StringComparison.Ordinal) &&
               (path.Length == parent.Length || path[parent.Length] is '/' or '?');
    }
}
