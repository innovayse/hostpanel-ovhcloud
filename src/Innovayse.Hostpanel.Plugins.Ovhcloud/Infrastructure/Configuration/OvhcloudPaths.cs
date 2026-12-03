namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// The paths of the calls, below the version segment. A value that goes into a path is escaped by the caller of these
/// builders, so an id can never add a segment of its own.
/// </summary>
public static class OvhcloudPaths
{
    /// <summary>
    /// The time of the API's clock (<c>GET /auth/time</c>), the one call that is not signed.
    /// </summary>
    public const string Time = "auth/time";

    /// <summary>
    /// The power on action of an instance.
    /// </summary>
    public const string StartAction = "start";

    /// <summary>
    /// The power off action of an instance.
    /// </summary>
    public const string StopAction = "stop";

    /// <summary>
    /// The reboot action of an instance.
    /// </summary>
    public const string RebootAction = "reboot";

    /// <summary>
    /// The reinstall action of an instance.
    /// </summary>
    public const string ReinstallAction = "reinstall";

    /// <summary>
    /// The resize action of an instance.
    /// </summary>
    public const string ResizeAction = "resize";

    /// <summary>
    /// The VNC console action of an instance.
    /// </summary>
    public const string VncAction = "vnc";

    /// <summary>
    /// Builds the path of the instances of a project.
    /// </summary>
    /// <param name="projectId">The project id, letters and digits only.</param>
    /// <returns>The path.</returns>
    public static string Instances(string projectId)
    {
        return $"cloud/project/{projectId}/instance";
    }

    /// <summary>
    /// Builds the path of one instance.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="instanceId">The instance id in canonical UUID form.</param>
    /// <returns>The path.</returns>
    public static string Instance(string projectId, string instanceId)
    {
        return $"{Instances(projectId)}/{Uri.EscapeDataString(instanceId)}";
    }

    /// <summary>
    /// Builds the path of an action of one instance.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="instanceId">The instance id.</param>
    /// <param name="action">One of the action constants of this class.</param>
    /// <returns>The path.</returns>
    public static string InstanceAction(string projectId, string instanceId, string action)
    {
        return $"{Instance(projectId, instanceId)}/{action}";
    }

    /// <summary>
    /// Builds the path of the flavors of a project.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <returns>The path.</returns>
    public static string Flavors(string projectId)
    {
        return $"cloud/project/{projectId}/flavor";
    }

    /// <summary>
    /// Builds the path of one flavor.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="flavorId">The flavor id, escaped here.</param>
    /// <returns>The path.</returns>
    public static string Flavor(string projectId, string flavorId)
    {
        return $"{Flavors(projectId)}/{Uri.EscapeDataString(flavorId)}";
    }

    /// <summary>
    /// Builds the path of the images of a project.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <returns>The path.</returns>
    public static string Images(string projectId)
    {
        return $"cloud/project/{projectId}/image";
    }

    /// <summary>
    /// Builds the path of one image.
    /// </summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="imageId">The image id as the host sent it, escaped here.</param>
    /// <returns>The path.</returns>
    public static string Image(string projectId, string imageId)
    {
        return $"{Images(projectId)}/{Uri.EscapeDataString(imageId)}";
    }
}
