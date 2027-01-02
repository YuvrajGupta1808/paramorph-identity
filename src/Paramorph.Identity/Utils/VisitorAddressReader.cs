using System.Net;
using System.Net.Sockets;

namespace Paramorph.Identity.Utils;

/// <summary>Turns an internet address into the key under which a visitor's requests are counted.</summary>
internal static class VisitorAddressReader
{
    private const string UnknownVisitor = "unknown";

    // One ordinary line has every address behind the first 64 bits, so more bits would count one person often.
    private const int NetworkLengthBytes = 8;

    /// <summary>Reads the key of a visitor.</summary>
    /// <param name="address">The address the request came from.</param>
    /// <returns>The IPv4 address, or the first 64 bits of an IPv6 address.</returns>
    internal static string ReadKey(IPAddress? address)
    {
        if (address is null)
        {
            return UnknownVisitor;
        }

        IPAddress plainAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return plainAddress.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(plainAddress.GetAddressBytes().AsSpan(0, NetworkLengthBytes))
            : plainAddress.ToString();
    }
}
