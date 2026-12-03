namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// An image of one region, as the plugin reads it.
/// </summary>
/// <param name="Id">The platform's id of the image, a UUID of its region; the id the host sends back.</param>
/// <param name="Name">The display name, for example <c>Ubuntu 24.04</c>.</param>
/// <param name="Region">The region the image belongs to.</param>
/// <param name="Status">The platform's status word; only <see cref="ActiveStatus"/> can be installed.</param>
public sealed record OvhcloudImage(string Id, string Name, string Region, string Status)
{
    /// <summary>
    /// The status word of an image that can be installed.
    /// </summary>
    public const string ActiveStatus = "active";

    /// <summary>
    /// Gets whether the image can be installed now.
    /// </summary>
    public bool IsActive => Status == ActiveStatus;
}
