using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// An instance as the API describes it (<c>cloud.instance.Instance</c>); only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the instance.</param>
/// <param name="Name">The instance name.</param>
/// <param name="Status">The status word.</param>
/// <param name="Region">The region.</param>
/// <param name="FlavorId">The id of the flavor.</param>
/// <param name="IpAddresses">The addresses of the instance, public and private.</param>
/// <param name="CurrentMonthOutgoingTraffic">The outgoing traffic of the current month in bytes, or <see langword="null"/>.</param>
internal sealed record OvhcloudInstanceWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("flavorId")] string? FlavorId,
    [property: JsonPropertyName("ipAddresses")] List<OvhcloudIpAddressWire?>? IpAddresses,
    [property: JsonPropertyName("currentMonthOutgoingTraffic")] long? CurrentMonthOutgoingTraffic);
