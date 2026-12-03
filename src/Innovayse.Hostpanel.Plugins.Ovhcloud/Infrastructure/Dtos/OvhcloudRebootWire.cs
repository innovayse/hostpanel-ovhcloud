using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// The body of a reboot (<c>cloud.ProjectInstanceRebootCreation</c>).
/// </summary>
/// <param name="Type">The reboot type, <c>soft</c> or <c>hard</c>.</param>
internal sealed record OvhcloudRebootWire([property: JsonPropertyName("type")] string Type);
