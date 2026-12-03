namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

/// <summary>
/// The final answers of OVHcloud that the plugin turns into an outcome instead of an exception. Every other answer (a
/// rate limit, a server error, any other client error, an answer that is not OVHcloud's own) leaves the result unknown and
/// is thrown. The values start at 1 and are never renumbered.
/// </summary>
public enum OvhcloudFailure
{
    /// <summary>
    /// The platform has no such resource: it answered HTTP 404 with its own error body whose <c>class</c> is
    /// <c>Client::NotFound</c>.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The credentials are invalid, expired or not granted this call: HTTP 401 or 403 with an error body in the platform's
    /// error shape.
    /// </summary>
    AccessDenied = 2,
}
