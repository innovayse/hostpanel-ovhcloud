namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// One request the plugin sent to the fake OVHcloud, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Address">The absolute address exactly as sent.</param>
/// <param name="Path">The absolute path, with the version segment.</param>
/// <param name="Query">The query arguments, names and values decoded.</param>
/// <param name="Body">The body as sent; empty when there was none.</param>
/// <param name="Headers">Every request header, names in their own case, values joined by a comma.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    Uri Address,
    string Path,
    IReadOnlyDictionary<string, string> Query,
    string Body,
    IReadOnlyDictionary<string, string> Headers)
{
    /// <summary>
    /// Reads a header.
    /// </summary>
    /// <param name="name">The header name.</param>
    /// <returns>The value, or an empty text when the request did not carry it.</returns>
    public string Header(string name)
    {
        return Headers.TryGetValue(name, out var value) ? value : string.Empty;
    }
}
