using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">The label of the call, one of <c>OvhcloudOperations</c>, used in log lines and exception messages.</param>
/// <param name="Path">The path below the version segment.</param>
/// <param name="Query">The query arguments in clear text.</param>
/// <param name="Body">The JSON text sent as the body, or <see langword="null"/> for none.</param>
/// <param name="Signed">Whether the call carries the credentials and the signature; only the clock is read without.</param>
internal sealed record OvhcloudCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    string? Body,
    bool Signed = true)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static OvhcloudCall Get(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new OvhcloudCall(HttpMethod.Get, operation, path, query, null);
    }

    /// <summary>
    /// Describes a call that starts something and sends no body.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>The call.</returns>
    public static OvhcloudCall Post(string operation, string path)
    {
        return new OvhcloudCall(HttpMethod.Post, operation, path, [], null);
    }

    /// <summary>
    /// Describes a call that starts something and sends a body.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The body.</param>
    /// <returns>The call.</returns>
    public static OvhcloudCall Post<TBody>(string operation, string path, TBody body)
        where TBody : class
    {
        return new OvhcloudCall(HttpMethod.Post, operation, path, [], JsonSerializer.Serialize(body, OvhcloudJson.Options));
    }

    /// <summary>
    /// Describes a call that deletes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>The call.</returns>
    public static OvhcloudCall Delete(string operation, string path)
    {
        return new OvhcloudCall(HttpMethod.Delete, operation, path, [], null);
    }
}
