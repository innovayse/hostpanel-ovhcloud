namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The rule for a Public Cloud region name, such as <c>GRA11</c>, <c>BHS5</c> or <c>EU-WEST-PAR</c>: 2 to 32 characters of
/// upper case ASCII letters, digits and hyphens, starting with a letter. The region goes into an address as a query
/// value and into a create, so a name outside the rule is refused before anything is sent.
/// </summary>
public static class OvhcloudRegions
{
    /// <summary>
    /// The fewest characters a region name has.
    /// </summary>
    public const int MinLength = 2;

    /// <summary>
    /// The most characters a region name has.
    /// </summary>
    public const int MaxLength = 32;

    /// <summary>
    /// The separator a region name may hold.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// Tells whether a region name is well formed.
    /// </summary>
    /// <param name="region">The name.</param>
    /// <returns><see langword="true"/> for a well formed name.</returns>
    public static bool IsValid(string? region)
    {
        if (region is null || region.Length < MinLength || region.Length > MaxLength || !char.IsAsciiLetterUpper(region[0]))
        {
            return false;
        }

        return region.All(character => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character == Hyphen);
    }
}
