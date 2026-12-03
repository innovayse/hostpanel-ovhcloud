using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// The body of a reinstall (<c>cloud.ProjectInstanceReinstallCreation</c>); the image is all the API takes.
/// </summary>
/// <param name="ImageId">The id of the image to install.</param>
internal sealed record OvhcloudReinstallWire([property: JsonPropertyName("imageId")] string ImageId);
