using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

/// <summary>
/// Where the API of one OVHcloud region answers and the credentials the plugin signs its requests with. The server record
/// carries them: the host name of the region (<see cref="OvhcloudApiHosts"/>), SSL on, no port or 443, the application key
/// in <see cref="PanelServerConnection.Username"/>, the application secret in
/// <see cref="PanelServerConnection.AccessHash"/>, the consumer key in <see cref="PanelServerConnection.ApiToken"/> and the
/// Public Cloud project id in <see cref="PanelServerConnection.AccountId"/>. The secret and the consumer key are stored
/// encrypted by the host and printed masked; this class keeps them private, never puts them in an address and never shows
/// them in <see cref="ToString"/>. A record that names another host or port, or is saved without SSL, gets no endpoint, so
/// a saved record can never steer a credential to a stranger or send it in clear text.
/// </summary>
public sealed class OvhcloudEndpoint
{
    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The longest a project id may be; the platform's ids are 32 hexadecimal characters.
    /// </summary>
    private const int MaxProjectIdLength = 64;

    /// <summary>
    /// The longest a key or a secret may be.
    /// </summary>
    private const int MaxCredentialLength = 256;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="host">The canonical host name of the region.</param>
    /// <param name="applicationKey">The application key; not a secret, but kept here for the header.</param>
    /// <param name="applicationSecret">The application secret. Secret.</param>
    /// <param name="consumerKey">The consumer key. Secret.</param>
    /// <param name="projectId">The Public Cloud project id.</param>
    private OvhcloudEndpoint(string host, string applicationKey, string applicationSecret, string consumerKey, string projectId)
    {
        BaseAddress = new UriBuilder(Uri.UriSchemeHttps, host, OvhcloudApiHosts.Port).Uri;
        ApplicationKey = applicationKey;
        ApplicationSecret = applicationSecret;
        ConsumerKey = consumerKey;
        ProjectId = projectId;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress { get; }

    /// <summary>
    /// Gets the application key, sent in the <c>X-Ovh-Application</c> header.
    /// </summary>
    public string ApplicationKey { get; }

    /// <summary>
    /// Gets the Public Cloud project id, the <c>serviceName</c> of every path.
    /// </summary>
    public string ProjectId { get; }

    /// <summary>
    /// Gets the application secret. Secret: read only by the signer and never logged.
    /// </summary>
    internal string ApplicationSecret { get; }

    /// <summary>
    /// Gets the consumer key. Secret: read only by the signer and the header builder and never logged.
    /// </summary>
    internal string ConsumerKey { get; }

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">The server record.</param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when a credential or the project id is missing or holds a character that
    /// would break a header or an address, SSL is off, or the host name or the port is not one of the API's.
    /// </returns>
    public static OvhcloudEndpoint? TryCreate(PanelServerConnection server)
    {
        var host = OvhcloudApiHosts.Find(server.Hostname);
        if (host is null || !server.UseSsl || (server.Port is { } port && port != OvhcloudApiHosts.Port))
        {
            return null;
        }

        if (!IsCredential(server.Username) || !IsCredential(server.AccessHash) || !IsCredential(server.ApiToken)
            || !IsProjectId(server.AccountId))
        {
            return null;
        }

        return new OvhcloudEndpoint(host, server.Username, server.AccessHash, server.ApiToken, server.AccountId);
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The path below the version segment, every segment already escaped.</param>
    /// <param name="query">The query arguments, holding every name and value in clear text.</param>
    /// <returns>The absolute address with the arguments escaped; it is also the text the signature covers.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            ArgumentSeparator,
            query.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = $"/{OvhcloudApiHosts.Version}/{path}", Query = text }.Uri;
    }

    /// <summary>
    /// Describes the endpoint without its secrets, so a log line or a failed assertion cannot leak them.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"OvhcloudEndpoint {{ BaseAddress = {BaseAddress}, ProjectId = {ProjectId}, ApplicationSecret = ***, ConsumerKey = *** }}";
    }

    /// <summary>
    /// Tells whether a credential is present and safe in a header: no space, no control character, and not too long.
    /// </summary>
    /// <param name="value">The credential.</param>
    /// <returns><see langword="true"/> for a usable credential.</returns>
    private static bool IsCredential([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value) && value.Length <= MaxCredentialLength
            && !value.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
    }

    /// <summary>
    /// Tells whether a project id is present and safe as a path segment: ASCII letters and digits only.
    /// </summary>
    /// <param name="value">The project id.</param>
    /// <returns><see langword="true"/> for a usable project id.</returns>
    private static bool IsProjectId([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? value)
    {
        return !string.IsNullOrEmpty(value) && value.Length <= MaxProjectIdLength && value.All(char.IsAsciiLetterOrDigit);
    }
}
