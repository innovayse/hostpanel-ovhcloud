using System.Text;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

/// <summary>
/// The answer of a console call (<c>cloud.instance.InstanceVnc</c>). The address is a secret and prints masked.
/// </summary>
/// <param name="Type">The console type.</param>
/// <param name="Url">The console address. Secret.</param>
internal sealed record OvhcloudVncWire(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("url")] string? Url)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Type = ").Append(Type).Append(", Url = ").Append(SecretMask.Text);
        return true;
    }
}
