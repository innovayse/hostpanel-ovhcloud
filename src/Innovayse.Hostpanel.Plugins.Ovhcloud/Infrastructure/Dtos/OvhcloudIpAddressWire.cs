using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// One address of an instance (<c>cloud.instance.IpAddress</c>); only the members the plugin reads.
/// </summary>
/// <param name="Ip">The address.</param>
/// <param name="Type">The type word, <c>public</c> or <c>private</c>.</param>
/// <param name="Version">The IP version, 4 or 6.</param>
internal sealed record OvhcloudIpAddressWire(
    [property: JsonPropertyName("ip")] string? Ip,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("version")] long? Version);
