namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// What the plugin asks the platform to create.
/// </summary>
/// <param name="Name">The instance name, which passed <see cref="OvhcloudNames.IsValid"/>; the key of the create.</param>
/// <param name="Region">The region, which passed <see cref="OvhcloudRegions.IsValid"/>.</param>
/// <param name="FlavorId">The id of the flavor in the region.</param>
/// <param name="ImageId">The id of the image in the region.</param>
/// <param name="UserData">The cloud-init user data built by <see cref="OvhcloudUserData"/>; it holds no secret.</param>
public sealed record OvhcloudNewInstance(string Name, string Region, string FlavorId, string ImageId, string UserData);
