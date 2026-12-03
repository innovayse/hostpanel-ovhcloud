namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// The names and words of the query arguments the plugin sends.
/// </summary>
public static class OvhcloudQuery
{
    /// <summary>
    /// The argument that narrows a list to one region.
    /// </summary>
    public const string Region = "region";

    /// <summary>
    /// The argument that narrows the image list to one operating system family.
    /// </summary>
    public const string OsType = "osType";

    /// <summary>
    /// The operating system family of the images the plugin lists.
    /// </summary>
    public const string Linux = "linux";

    /// <summary>
    /// The reboot type of a restart: the guest is asked to restart.
    /// </summary>
    public const string SoftReboot = "soft";
}
