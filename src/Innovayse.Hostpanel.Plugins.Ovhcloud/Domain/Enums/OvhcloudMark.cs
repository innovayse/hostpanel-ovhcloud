namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

/// <summary>
/// A mark the plugin keeps about an instance in the host's plugin store. The values start at 1 and are never
/// renumbered; a mark is stored by its word (<see cref="OvhcloudMarkKeys"/>), never by its number.
/// </summary>
public enum OvhcloudMark
{
    /// <summary>
    /// The host suspended the instance: the plugin powered it off and refuses to start or change it until it is
    /// unsuspended. OVHcloud has no suspension of its own for a Public Cloud instance that the plugin could use.
    /// </summary>
    Suspended = 1,
}
