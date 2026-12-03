namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// The rule for the SSH public key of a create: one OpenSSH public key on one line, a key type, a space and the base64
/// key, optionally followed by a comment. It travels in the cloud-init user data of the create, so a line break, a control
/// character or a quote, any of which could end the value and add cloud-init directives of its own, is refused.
/// </summary>
public static class OvhcloudSshKeys
{
    /// <summary>
    /// The most characters a key may have; an RSA key of 16384 bits fits.
    /// </summary>
    public const int MaxLength = 16384;

    /// <summary>
    /// The separator between the key type, the key and the comment.
    /// </summary>
    private const char Space = ' ';

    /// <summary>
    /// The most parts a key line has: the type, the key and the comment.
    /// </summary>
    private const int MaxParts = 3;

    /// <summary>
    /// The key types the plugin accepts, as OpenSSH writes them.
    /// </summary>
    private static readonly string[] KeyTypes =
    [
        "ssh-ed25519",
        "ssh-rsa",
        "ecdsa-sha2-nistp256",
        "ecdsa-sha2-nistp384",
        "ecdsa-sha2-nistp521",
        "sk-ssh-ed25519@openssh.com",
        "sk-ecdsa-sha2-nistp256@openssh.com",
    ];

    /// <summary>
    /// Tells whether a text is one OpenSSH public key on one line.
    /// </summary>
    /// <param name="key">The key the host sent.</param>
    /// <returns><see langword="true"/> for a well formed key.</returns>
    public static bool IsValid(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxLength || key.Any(IsUnsafe))
        {
            return false;
        }

        var parts = key.Split(Space, MaxParts);
        if (parts.Length < 2 || !KeyTypes.Contains(parts[0], StringComparer.Ordinal) || parts[1].Length == 0)
        {
            return false;
        }

        var buffer = new byte[parts[1].Length];
        return Convert.TryFromBase64String(parts[1], buffer, out _);
    }

    /// <summary>
    /// Tells whether a character could change the meaning of the user data the key is written into.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a control character or a quote.</returns>
    private static bool IsUnsafe(char character)
    {
        return char.IsControl(character) || character is '\'' or '"';
    }
}
