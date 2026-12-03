namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// The headers of a signed request, as OVHcloud's API and its own client libraries name them.
/// </summary>
public static class OvhcloudHeaders
{
    /// <summary>
    /// The application key.
    /// </summary>
    public const string Application = "X-Ovh-Application";

    /// <summary>
    /// The consumer key. Secret.
    /// </summary>
    public const string Consumer = "X-Ovh-Consumer";

    /// <summary>
    /// The time stamp the signature covers, in whole seconds since the Unix epoch on the API's clock.
    /// </summary>
    public const string Timestamp = "X-Ovh-Timestamp";

    /// <summary>
    /// The signature: <c>$1$</c> and the SHA-1 of the secret, the consumer key, the method, the address, the body and the
    /// time stamp joined by <c>+</c>, in lower case hexadecimal.
    /// </summary>
    public const string Signature = "X-Ovh-Signature";
}
