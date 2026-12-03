using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// A Public Cloud instance as the plugin reads it.
/// </summary>
/// <param name="Id">The platform's id of the instance, a UUID in canonical form; also the provisioning reference.</param>
/// <param name="Name">The instance name.</param>
/// <param name="Region">The region the instance runs in, for example <c>GRA11</c>.</param>
/// <param name="FlavorId">The id of the flavor (plan) the instance is on.</param>
/// <param name="Status">The state the plugin acts on.</param>
/// <param name="Ipv4Address">The public IPv4 address, or <see langword="null"/> when the platform shows none yet.</param>
/// <param name="Ipv6Address">The public IPv6 address, or <see langword="null"/> when the platform shows none.</param>
/// <param name="OutgoingTrafficBytes">
/// The outgoing traffic of the current month in bytes (<c>currentMonthOutgoingTraffic</c>), or <see langword="null"/>
/// when the platform does not report it.
/// </param>
public sealed record OvhcloudInstance(
    string Id,
    string Name,
    string Region,
    string FlavorId,
    OvhcloudInstanceStatus Status,
    string? Ipv4Address,
    string? Ipv6Address,
    long? OutgoingTrafficBytes)
{
    /// <summary>
    /// Gets whether the instance is in no change and in a state an operation can act on: running or powered off.
    /// </summary>
    public bool IsSettled => Status is OvhcloudInstanceStatus.Running or OvhcloudInstanceStatus.Stopped;
}
