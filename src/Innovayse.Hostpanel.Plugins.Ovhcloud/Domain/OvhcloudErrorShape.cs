namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The parts of an error body of the platform that the plugin compares. The <c>message</c> is never read: it is the
/// platform's own sentence and is neither returned nor logged.
/// </summary>
/// <param name="Class">The <c>class</c> of the error, for example <c>Client::NotFound</c>, or <see langword="null"/>.</param>
/// <param name="ErrorCode">The <c>errorCode</c> of an authentication error, for example <c>INVALID_CREDENTIAL</c>, or <see langword="null"/>.</param>
public sealed record OvhcloudErrorShape(string? Class, string? ErrorCode)
{
    /// <summary>
    /// Gets whether the body names an error at all, which tells an answer of the platform from one of a proxy.
    /// </summary>
    public bool IsPlatformError => !string.IsNullOrEmpty(Class) || !string.IsNullOrEmpty(ErrorCode);
}
