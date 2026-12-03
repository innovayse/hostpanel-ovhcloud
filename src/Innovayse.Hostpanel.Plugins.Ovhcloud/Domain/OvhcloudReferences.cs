using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The provisioning reference of a virtual server: the platform's id of the instance, a UUID written in its canonical
/// lower case form with hyphens. A reference in any other shape was not issued by the plugin and names no instance, so it
/// is never put in an address.
/// </summary>
public static class OvhcloudReferences
{
    /// <summary>
    /// The format of a UUID with hyphens and no braces.
    /// </summary>
    private const string UuidFormat = "D";

    /// <summary>
    /// Reads a reference.
    /// </summary>
    /// <param name="reference">The reference the host kept, or <see langword="null"/> when it has none.</param>
    /// <param name="id">The instance id in canonical form, or <see langword="null"/> when the reference is not one.</param>
    /// <returns><see langword="true"/> when the reference is a UUID.</returns>
    public static bool TryParse(string? reference, [NotNullWhen(true)] out string? id)
    {
        if (reference is not null && Guid.TryParseExact(reference, UuidFormat, out var parsed))
        {
            id = parsed.ToString(UuidFormat);
            return true;
        }

        id = null;
        return false;
    }
}
