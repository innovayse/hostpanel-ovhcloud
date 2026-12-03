using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// An image as the API describes it (<c>cloud.image.Image</c>); only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the image.</param>
/// <param name="Name">The display name.</param>
/// <param name="Region">The region.</param>
/// <param name="Status">The status word.</param>
internal sealed record OvhcloudImageWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("status")] string? Status);
