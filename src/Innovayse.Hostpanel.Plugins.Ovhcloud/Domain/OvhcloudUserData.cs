namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// Builds the cloud-init user data of a create, the API's documented way (<c>userData</c>, "configuration information or
/// scripts to use upon launch") to configure an instance. It authorizes the client's SSH public key for the image's
/// default user and nothing else. It never holds a password: user data stays readable from inside the instance through
/// the metadata service, so a secret in it would be readable by every user of the server.
/// </summary>
public static class OvhcloudUserData
{
    /// <summary>
    /// The first line cloud-init needs to read the data as cloud config.
    /// </summary>
    private const string Header = "#cloud-config";

    /// <summary>
    /// Builds the user data.
    /// </summary>
    /// <param name="sshPublicKey">The key, which passed <see cref="OvhcloudSshKeys.IsValid"/>.</param>
    /// <returns>The cloud config text, lines separated by a line feed.</returns>
    /// <exception cref="ArgumentException">The key is not one OpenSSH public key on one line.</exception>
    public static string ForKey(string sshPublicKey)
    {
        if (!OvhcloudSshKeys.IsValid(sshPublicKey))
        {
            throw new ArgumentException("The SSH public key is not one OpenSSH key on one line.", nameof(sshPublicKey));
        }

        // The key is written as a single quoted YAML scalar: a valid key holds no quote, so nothing can end it early.
        return Header + "\nssh_authorized_keys:\n  - '" + sshPublicKey + "'\n";
    }
}
