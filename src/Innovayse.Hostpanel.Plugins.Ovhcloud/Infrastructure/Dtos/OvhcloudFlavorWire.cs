using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// A flavor as the API describes it (<c>cloud.flavor.Flavor</c>); only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the flavor.</param>
/// <param name="Name">The flavor name.</param>
/// <param name="Region">The region.</param>
/// <param name="OsType">The operating system family.</param>
/// <param name="Vcpus">The number of virtual processors.</param>
/// <param name="Ram">The memory in GiB.</param>
/// <param name="Disk">The disk size in GB.</param>
/// <param name="Available">Whether the flavor is in stock.</param>
/// <param name="Quota">How many more instances of the flavor the quota allows.</param>
internal sealed record OvhcloudFlavorWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("osType")] string? OsType,
    [property: JsonPropertyName("vcpus")] int? Vcpus,
    [property: JsonPropertyName("ram")] long? Ram,
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("available")] bool? Available,
    [property: JsonPropertyName("quota")] long? Quota);
