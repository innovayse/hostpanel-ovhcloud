using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Infrastructure;

/// <summary>
/// The endpoint built from a server record: which records may receive the credentials, and that it never prints them.
/// </summary>
public sealed class OvhcloudEndpointTests
{
    /// <summary>
    /// Each of the three API regions is accepted by its host name, in any case.
    /// </summary>
    /// <param name="host">The host name saved.</param>
    /// <param name="expected">The address the endpoint calls.</param>
    [Theory]
    [InlineData("eu.api.ovh.com", "https://eu.api.ovh.com/")]
    [InlineData("CA.API.OVH.COM", "https://ca.api.ovh.com/")]
    [InlineData("api.us.ovhcloud.com", "https://api.us.ovhcloud.com/")]
    public void TryCreate_ApiRegion_IsAccepted(string host, string expected)
    {
        var endpoint = OvhcloudEndpoint.TryCreate(ProviderHarness.Server(host: host));

        Assert.NotNull(endpoint);
        Assert.Equal(expected, endpoint.BaseAddress.AbsoluteUri);
    }

    /// <summary>
    /// A record that names another host, another port, no SSL, a missing credential or a malformed project id gets no
    /// endpoint, so no credential is ever sent with it.
    /// </summary>
    [Fact]
    public void TryCreate_UnsafeRecords_GetNoEndpoint()
    {
        var good = ProviderHarness.Server();

        Assert.Null(OvhcloudEndpoint.TryCreate(ProviderHarness.Server(host: "eu.api.ovh.com.example.test")));
        Assert.Null(OvhcloudEndpoint.TryCreate(good with { Port = 8443 }));
        Assert.Null(OvhcloudEndpoint.TryCreate(ProviderHarness.Server(useSsl: false)));
        Assert.Null(OvhcloudEndpoint.TryCreate(ProviderHarness.Server(consumerKey: null)));
        Assert.Null(OvhcloudEndpoint.TryCreate(good with { AccessHash = null }));
        Assert.Null(OvhcloudEndpoint.TryCreate(good with { Username = "key with space" }));
        Assert.Null(OvhcloudEndpoint.TryCreate(ProviderHarness.Server(projectId: "../other")));
        Assert.NotNull(OvhcloudEndpoint.TryCreate(good with { Port = 443 }));
    }

    /// <summary>
    /// The printed endpoint holds neither the application secret nor the consumer key.
    /// </summary>
    [Fact]
    public void ToString_Endpoint_HidesTheSecrets()
    {
        var endpoint = OvhcloudEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.DoesNotContain(FakeOvhcloud.ApplicationSecret, endpoint.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(FakeOvhcloud.ConsumerKey, endpoint.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Query values are escaped, so a value can never add an argument of its own.
    /// </summary>
    [Fact]
    public void Resolve_QueryValue_IsEscaped()
    {
        var endpoint = OvhcloudEndpoint.TryCreate(ProviderHarness.Server());
        Assert.NotNull(endpoint);

        var address = endpoint.Resolve("cloud/project/p/flavor", [new KeyValuePair<string, string>("region", "GRA11&x=1")]);

        Assert.Equal("https://eu.api.ovh.com/1.0/cloud/project/p/flavor?region=GRA11%26x%3D1", address.AbsoluteUri);
    }
}
