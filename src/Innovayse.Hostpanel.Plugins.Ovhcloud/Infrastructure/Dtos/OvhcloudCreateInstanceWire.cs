using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// The body of a create (<c>cloud.ProjectInstanceCreation</c>); only the members the plugin sends. It holds no secret: the
/// user data carries a public key only.
/// </summary>
/// <param name="Name">The instance name.</param>
/// <param name="Region">The region.</param>
/// <param name="FlavorId">The id of the flavor.</param>
/// <param name="ImageId">The id of the image.</param>
/// <param name="UserData">The cloud-init user data.</param>
internal sealed record OvhcloudCreateInstanceWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("region")] string Region,
    [property: JsonPropertyName("flavorId")] string FlavorId,
    [property: JsonPropertyName("imageId")] string ImageId,
    [property: JsonPropertyName("userData")] string UserData);
