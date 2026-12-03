using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// An error body of the API; only the members the plugin compares. The <c>message</c> is deliberately not mapped, so the
/// platform's own sentence never enters the plugin.
/// </summary>
/// <param name="Class">The error class, for example <c>Client::NotFound</c>.</param>
/// <param name="ErrorCode">The error code of an authentication error, for example <c>INVALID_CREDENTIAL</c>.</param>
internal sealed record OvhcloudErrorWire(
    [property: JsonPropertyName("class")] string? Class,
    [property: JsonPropertyName("errorCode")] string? ErrorCode);
