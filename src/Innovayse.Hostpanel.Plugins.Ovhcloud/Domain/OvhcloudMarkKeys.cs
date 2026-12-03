using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// Names the keys of the plugin store that hold the marks of an instance. A key is 1 to 200 characters of letters,
/// digits, <c>.</c>, <c>-</c>, <c>_</c> and <c>:</c>, which these keys keep to: an instance id is a UUID of 36 characters.
/// </summary>
public static class OvhcloudMarkKeys
{
    /// <summary>
    /// The start of every key; the store is the plugin's own, so no plugin id is needed.
    /// </summary>
    public const string Prefix = "instance:";

    /// <summary>
    /// The value stored under a key whose mark is set. The mark is the key's presence, so the text only has to be non
    /// empty.
    /// </summary>
    public const string SetValue = "1";

    /// <summary>
    /// The word of the suspended mark in a key.
    /// </summary>
    private const string SuspendedWord = "suspended";

    /// <summary>
    /// Builds the key that holds one mark of one instance. Instance ids are UUIDs, unique across projects, so the id alone
    /// tells instances apart, whichever project they belong to.
    /// </summary>
    /// <param name="id">The platform's id of the instance, in the canonical form of <see cref="OvhcloudReferences"/>.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">The mark is a value this code does not handle.</exception>
    public static string For(string id, OvhcloudMark mark)
    {
        var word = mark switch
        {
            OvhcloudMark.Suspended => SuspendedWord,
            _ => throw new InvalidOperationException("The mark is a value this code does not handle."),
        };
        return Prefix + id + ":" + word;
    }
}
