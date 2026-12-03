using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Domain;

/// <summary>
/// How a client gets into a new server: the SSH key rule, the cloud-init user data built from it, and the public
/// addresses picked from the instance.
/// </summary>
public sealed class OvhcloudAccessTests
{
    /// <summary>
    /// The sample key of the tests.
    /// </summary>
    private const string Key = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGZha2Uta2V5LWZvci10ZXN0cy1vbmx5LTAwMDAwMDA= client@example.test";

    /// <summary>
    /// One OpenSSH key on one line is accepted; a line break, a quote, an unknown type or bad base64 is refused.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData(Key, true)]
    [InlineData("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGZha2Uta2V5LWZvci10ZXN0cy1vbmx5LTAwMDAwMDA=", true)]
    [InlineData("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGZha2Uta2V5LWZvci10ZXN0cy1vbmx5LTAwMDAwMDA= a'b", false)]
    [InlineData("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGZha2Uta2V5LWZvci10ZXN0cy1vbmx5LTAwMDAwMDA=\nruncmd: [x]", false)]
    [InlineData("ssh-dss AAAAB3NzaC1kc3M=", false)]
    [InlineData("ssh-ed25519 not*base64", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SshKeys_IsValid_AcceptsOneKeyOnOneLine(string? key, bool valid)
    {
        Assert.Equal(valid, OvhcloudSshKeys.IsValid(key));
    }

    /// <summary>
    /// The user data is cloud config that authorizes the key and holds nothing else.
    /// </summary>
    [Fact]
    public void UserData_ForKey_AuthorizesTheKeyOnly()
    {
        var data = OvhcloudUserData.ForKey(Key);

        Assert.Equal("#cloud-config\nssh_authorized_keys:\n  - '" + Key + "'\n", data);
    }

    /// <summary>
    /// A key that is not valid is never written into user data.
    /// </summary>
    [Fact]
    public void UserData_ForKey_RefusesAnUnsafeKey()
    {
        Assert.Throws<ArgumentException>(() => OvhcloudUserData.ForKey("ssh-ed25519 AAAA\nruncmd: [reboot]"));
    }

    /// <summary>
    /// The public address of each version is picked; private and malformed entries are skipped.
    /// </summary>
    [Fact]
    public void Addresses_PickPublic_SkipsPrivateAndMalformedEntries()
    {
        var entries = new List<(string? Ip, string? Type, long Version)>
        {
            ("10.0.0.5", "private", 4),
            ("not-an-ip", "public", 4),
            ("2001:db8::1", "public", 4),
            ("192.0.2.10", "public", 4),
            ("2001:db8::10", "public", 6),
        };

        Assert.Equal("192.0.2.10", OvhcloudAddresses.PickPublic(entries, OvhcloudAddresses.Version4));
        Assert.Equal("2001:db8::10", OvhcloudAddresses.PickPublic(entries, OvhcloudAddresses.Version6));
        Assert.Null(OvhcloudAddresses.PickPublic([("10.0.0.5", "private", 4)], OvhcloudAddresses.Version4));
    }
}
