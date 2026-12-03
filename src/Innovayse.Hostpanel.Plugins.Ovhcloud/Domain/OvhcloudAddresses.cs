using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// Picks the public addresses of an instance from the <c>ipAddresses</c> the platform lists. An entry counts only when
/// its <c>type</c> is <see cref="PublicType"/>, its <c>version</c> matches and its <c>ip</c> parses as an address of that
/// family, so a private network address is never handed to the host as the server's address.
/// </summary>
public static class OvhcloudAddresses
{
    /// <summary>
    /// The type word of a public address.
    /// </summary>
    public const string PublicType = "public";

    /// <summary>
    /// The version number of an IPv4 address.
    /// </summary>
    public const long Version4 = 4;

    /// <summary>
    /// The version number of an IPv6 address.
    /// </summary>
    public const long Version6 = 6;

    /// <summary>
    /// Picks the first public address of one version.
    /// </summary>
    /// <param name="entries">The addresses as (address text, type word, version number).</param>
    /// <param name="version"><see cref="Version4"/> or <see cref="Version6"/>.</param>
    /// <returns>The address in its normal text form, or <see langword="null"/> when there is none.</returns>
    public static string? PickPublic(IEnumerable<(string? Ip, string? Type, long Version)> entries, long version)
    {
        var family = version == Version4 ? AddressFamily.InterNetwork : AddressFamily.InterNetworkV6;
        foreach (var (ip, type, entryVersion) in entries)
        {
            if (type == PublicType && entryVersion == version && IPAddress.TryParse(ip, out var address)
                && address.AddressFamily == family)
            {
                return address.ToString();
            }
        }

        return null;
    }
}
