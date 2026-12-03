namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls, used in log lines and exception messages. A label never holds a value of the call.
/// </summary>
public static class OvhcloudOperations
{
    /// <summary>
    /// Reading the API's clock.
    /// </summary>
    public const string ReadTime = "read time";

    /// <summary>
    /// Reading one instance.
    /// </summary>
    public const string GetInstance = "get instance";

    /// <summary>
    /// Listing the instances.
    /// </summary>
    public const string ListInstances = "list instances";

    /// <summary>
    /// Listing the flavors.
    /// </summary>
    public const string ListFlavors = "list flavors";

    /// <summary>
    /// Reading one flavor.
    /// </summary>
    public const string GetFlavor = "get flavor";

    /// <summary>
    /// Listing the images.
    /// </summary>
    public const string ListImages = "list images";

    /// <summary>
    /// Reading one image.
    /// </summary>
    public const string GetImage = "get image";

    /// <summary>
    /// Creating an instance.
    /// </summary>
    public const string CreateInstance = "create instance";

    /// <summary>
    /// Powering an instance on.
    /// </summary>
    public const string Start = "start instance";

    /// <summary>
    /// Powering an instance off.
    /// </summary>
    public const string Stop = "stop instance";

    /// <summary>
    /// Restarting an instance.
    /// </summary>
    public const string Reboot = "reboot instance";

    /// <summary>
    /// Deleting an instance.
    /// </summary>
    public const string Delete = "delete instance";

    /// <summary>
    /// Reinstalling an instance.
    /// </summary>
    public const string Reinstall = "reinstall instance";

    /// <summary>
    /// Moving an instance to another flavor.
    /// </summary>
    public const string Resize = "resize instance";

    /// <summary>
    /// Opening a console session.
    /// </summary>
    public const string Console = "open console";
}
