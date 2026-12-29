using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace BossOfTheDungeons.Transport.Relay;

// The relay's certificate pin is public. The separate host key can only be
// read from a local file and never enters a Uri. Room IDs are not credentials.
public sealed class RelayAddress
{
    private RelayAddress(Uri origin, string fingerprint, string? room)
    {
        Origin = origin;
        Fingerprint = fingerprint;
        Room = room;
    }

    public Uri Origin { get; }
    public string Fingerprint { get; }
    public string? Room { get; }
    public Uri Address => new(Origin, "/relay/" + Fingerprint);
    public Uri Invitation(string room) => new(Origin, $"/relay/{Fingerprint}/room/{room}");

    public static bool IsOrigin(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || uri.Port < 1 ||
            uri.OriginalString.Contains('@') || !uri.OriginalString.All(char.IsAscii)) return false;
        string host;
        try { host = uri.IdnHost; }
        catch (UriFormatException) { return false; }
        if (uri.HostNameType == UriHostNameType.Dns)
        {
            if (host.Length > 253 || host.Split('.').Any(part => part.Length is < 1 or > 63 ||
                part[0] == '-' || part[^1] == '-' || part.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')))
                return false;
        }
        else if (!IPAddress.TryParse(host, out var ip) || ip.Equals(IPAddress.Any) ||
            ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.Broadcast) || ip.IsIPv6Multicast ||
            ip.IsIPv4MappedToIPv6 || ip.GetAddressBytes() is [>= 224, _, _, _]) return false;

        // Uri normalizes dot segments, alternate IP spellings, escapes and
        // controls. Compare with the actual input before making a connection.
        string authority = uri.GetLeftPart(UriPartial.Authority);
        bool Exact(string value) => uri.OriginalString.Equals(value, StringComparison.OrdinalIgnoreCase) ||
            uri.OriginalString.Equals(value + "/", StringComparison.OrdinalIgnoreCase);
        return Exact(authority) || uri.IsDefaultPort && Exact(authority + ":443");
    }

    public static bool TryParse(Uri uri, bool invitation, [NotNullWhen(true)] out RelayAddress? result)
    {
        result = null;
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || uri.OriginalString.Length > 440) return false;
        string[] fields = uri.OriginalString.Split('/');
        if (fields.Length != (invitation ? 7 : 5) || fields[3] != "relay" ||
            fields[4].Length != 64 || !fields[4].All(char.IsAsciiHexDigit) ||
            invitation && (fields[5] != "room" || fields[6].Length != 32 || !fields[6].All(char.IsAsciiHexDigitLower)))
            return false;
        if (!Uri.TryCreate(string.Join('/', fields, 0, 3), UriKind.Absolute, out var origin) ||
            !IsOrigin(origin)) return false;
        result = new RelayAddress(origin, fields[4].ToUpperInvariant(), invitation ? fields[6] : null);
        return true;
    }

    public static RelayAddress ForOperator(Uri origin, string fingerprint)
    {
        if (!IsOrigin(origin)) throw new ArgumentException("Нужен адрес HTTPS без пути.");
        return new RelayAddress(origin, fingerprint, null);
    }
}
