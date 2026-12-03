namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// The three API regions of OVHcloud, by the host name of their API, as OVHcloud's own client libraries list them
/// (<c>ovh-eu</c>, <c>ovh-ca</c>, <c>ovh-us</c>). The operator picks the region by saving its host name on the server
/// record; no other host is ever sent a credential. An account belongs to one region, so one server record is one region.
/// </summary>
public static class OvhcloudApiHosts
{
    /// <summary>
    /// The API of OVHcloud Europe.
    /// </summary>
    public const string Europe = "eu.api.ovh.com";

    /// <summary>
    /// The API of OVHcloud Canada.
    /// </summary>
    public const string Canada = "ca.api.ovh.com";

    /// <summary>
    /// The API of OVHcloud United States.
    /// </summary>
    public const string UnitedStates = "api.us.ovhcloud.com";

    /// <summary>
    /// The HTTPS port every region answers on.
    /// </summary>
    public const int Port = 443;

    /// <summary>
    /// The version segment that starts every path.
    /// </summary>
    public const string Version = "1.0";

    /// <summary>
    /// Gets every host name the plugin sends a request to.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [Europe, Canada, UnitedStates];

    /// <summary>
    /// Finds the canonical host name of a region.
    /// </summary>
    /// <param name="hostname">The host name the operator saved, in any case.</param>
    /// <returns>The host name as written here, or <see langword="null"/> when it is not one of the three.</returns>
    public static string? Find(string? hostname)
    {
        return All.FirstOrDefault(host => string.Equals(host, hostname, StringComparison.OrdinalIgnoreCase));
    }
}
