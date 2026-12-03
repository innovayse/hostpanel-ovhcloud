namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The rule for an instance name. The host also uses the name as the host name of the server, so the plugin accepts a
/// host name label: 1 to 63 characters of lower case ASCII letters, digits and hyphens, starting and ending with a letter
/// or a digit. The API documents no rule of its own for <c>name</c>; this is the plugin's choice, so a name read back is
/// the name that was sent and the create can be keyed on it.
/// </summary>
public static class OvhcloudNames
{
    /// <summary>
    /// The most characters a name may have: the length of one DNS label.
    /// </summary>
    public const int MaxLength = 63;

    /// <summary>
    /// The separator a name may hold between two letters or digits.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// Tells whether a name is one the plugin accepts.
    /// </summary>
    /// <param name="name">The name the host chose.</param>
    /// <returns><see langword="true"/> for a host name label in lower case.</returns>
    public static bool IsValid(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
        {
            return false;
        }

        if (name[0] == Hyphen || name[^1] == Hyphen)
        {
            return false;
        }

        return name.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == Hyphen);
    }
}
