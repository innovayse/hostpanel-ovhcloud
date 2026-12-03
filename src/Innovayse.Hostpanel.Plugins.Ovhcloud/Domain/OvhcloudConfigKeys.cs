namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The keys of the plugin settings in <c>plugin.json</c>, written once. A key is never renamed in a release.
/// </summary>
public static class OvhcloudConfigKeys
{
    /// <summary>
    /// The Public Cloud region new instances are created in and whose flavors and images are listed, for example
    /// <c>GRA11</c>.
    /// </summary>
    public const string Region = "region";
}
