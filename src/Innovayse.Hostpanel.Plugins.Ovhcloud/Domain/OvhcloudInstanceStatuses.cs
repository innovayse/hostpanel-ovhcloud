using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// Reads the platform's <c>status</c> word of an instance (<c>cloud.instance.InstanceStatusEnum</c> of the API schema).
/// A word is read by its exact spelling with a <c>switch</c>, never with <c>Enum.TryParse</c>, which also accepts comma
/// lists and numbers. A word the plugin does not know is <see cref="OvhcloudInstanceStatus.Blocked"/>, so the plugin never
/// acts on an instance whose state it does not understand.
/// </summary>
public static class OvhcloudInstanceStatuses
{
    /// <summary>
    /// The word of a running instance.
    /// </summary>
    public const string Active = "ACTIVE";

    /// <summary>
    /// The word of an instance that is powered off.
    /// </summary>
    public const string Shutoff = "SHUTOFF";

    /// <summary>
    /// The other word the schema lists for an instance that is powered off.
    /// </summary>
    public const string Stopped = "STOPPED";

    /// <summary>
    /// The word of an instance that is being built.
    /// </summary>
    public const string Build = "BUILD";

    /// <summary>
    /// The word of an instance that is being reinstalled.
    /// </summary>
    public const string Rebuild = "REBUILD";

    /// <summary>
    /// The word of an instance that is being deleted.
    /// </summary>
    public const string Deleting = "DELETING";

    /// <summary>
    /// The word of an instance that has been deleted.
    /// </summary>
    public const string Deleted = "DELETED";

    /// <summary>
    /// The word of an instance that is being moved to another flavor.
    /// </summary>
    public const string Resize = "RESIZE";

    /// <summary>
    /// The word of an instance that failed.
    /// </summary>
    public const string Error = "ERROR";

    /// <summary>
    /// Reads a status word.
    /// </summary>
    /// <param name="word">The word, or <see langword="null"/> when the answer had none.</param>
    /// <returns>The state the plugin acts on.</returns>
    public static OvhcloudInstanceStatus Parse(string? word)
    {
        return word switch
        {
            Active => OvhcloudInstanceStatus.Running,
            Shutoff or Stopped => OvhcloudInstanceStatus.Stopped,
            Build or "BUILDING" or "HARD_REBOOT" or "REBOOT" or Rebuild or Resize or "RESIZED" or "VERIFY_RESIZE"
                or "REVERT_RESIZE" or "MIGRATING" or "PASSWORD" or "RESCUING" or "UNRESCUING" or "SHELVING"
                or "UNSHELVING" or "SNAPSHOTTING" or "RESUMING" or Deleting => OvhcloudInstanceStatus.Changing,
            Deleted or "SOFT_DELETED" => OvhcloudInstanceStatus.Deleted,
            _ => OvhcloudInstanceStatus.Blocked,
        };
    }
}
