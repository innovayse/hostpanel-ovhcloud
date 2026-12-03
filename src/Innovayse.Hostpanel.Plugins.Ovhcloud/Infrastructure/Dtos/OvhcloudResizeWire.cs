using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// The body of a resize (<c>cloud.ProjectInstanceResizeCreation</c>).
/// </summary>
/// <param name="FlavorId">The id of the flavor to move to.</param>
internal sealed record OvhcloudResizeWire([property: JsonPropertyName("flavorId")] string FlavorId);
