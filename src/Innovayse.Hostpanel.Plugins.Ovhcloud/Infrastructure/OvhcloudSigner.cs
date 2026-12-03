using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// Computes the request signature the API requires: <c>"$1$" + SHA1_HEX(AS+"+"+CK+"+"+METHOD+"+"+QUERY+"+"+BODY+"+"+TSTAMP)</c>,
/// where AS is the application secret, CK the consumer key, METHOD the upper case HTTP method, QUERY the full address as
/// sent, BODY the body as sent (empty when there is none) and TSTAMP the time stamp on the API's clock. SHA-1 is the
/// vendor's choice; the plugin has no say in it. The result is a secret and is never logged.
/// </summary>
internal static class OvhcloudSigner
{
    /// <summary>
    /// The prefix of every signature, naming the signature version.
    /// </summary>
    private const string Prefix = "$1$";

    /// <summary>
    /// The separator between the signed parts.
    /// </summary>
    private const char Separator = '+';

    /// <summary>
    /// Signs one request.
    /// </summary>
    /// <param name="applicationSecret">The application secret.</param>
    /// <param name="consumerKey">The consumer key.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="address">The absolute address exactly as sent.</param>
    /// <param name="body">The body exactly as sent, or an empty text.</param>
    /// <param name="timestamp">The time stamp, in whole seconds since the Unix epoch on the API's clock.</param>
    /// <returns>The value of the signature header.</returns>
    public static string Sign(
        string applicationSecret,
        string consumerKey,
        HttpMethod method,
        string address,
        string body,
        long timestamp)
    {
        var text = new StringBuilder()
            .Append(applicationSecret).Append(Separator)
            .Append(consumerKey).Append(Separator)
            .Append(method.Method.ToUpperInvariant()).Append(Separator)
            .Append(address).Append(Separator)
            .Append(body).Append(Separator)
            .Append(timestamp.ToString(CultureInfo.InvariantCulture))
            .ToString();
        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(text));
        return Prefix + Convert.ToHexString(hash).ToLowerInvariant();
    }
}
