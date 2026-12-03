namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

/// <summary>
/// The state of an instance as the plugin acts on it, read from the platform's <c>status</c> word by
/// <see cref="OvhcloudInstanceStatuses.Parse"/>. The values start at 1 and are never renumbered.
/// </summary>
public enum OvhcloudInstanceStatus
{
    /// <summary>
    /// The instance is running (<c>ACTIVE</c>).
    /// </summary>
    Running = 1,

    /// <summary>
    /// The instance is powered off (<c>SHUTOFF</c> or <c>STOPPED</c>). OVHcloud still bills it.
    /// </summary>
    Stopped = 2,

    /// <summary>
    /// The instance is being built, rebooted, reinstalled, resized, deleted or otherwise changed, and settles by itself.
    /// </summary>
    Changing = 3,

    /// <summary>
    /// The instance is in a state the plugin does not act on and that does not settle by itself: an error, a rescue, a
    /// pause, a shelve, a suspension of the platform's own, or a word the plugin does not know.
    /// </summary>
    Blocked = 4,

    /// <summary>
    /// The platform shows the instance as deleted (<c>DELETED</c> or <c>SOFT_DELETED</c>).
    /// </summary>
    Deleted = 5,
}
