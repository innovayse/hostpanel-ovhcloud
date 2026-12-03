using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Application;

/// <summary>
/// The create: the request it sends, the refusals it decides before anything is created, and the idempotency that keeps a
/// retry from buying a second server.
/// </summary>
public sealed class OvhcloudCreateTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// A fresh name creates one instance in the configured region from the flavor and the image, waits until it runs and
    /// answers its id and public addresses without a password.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_FreshName_CreatesAndAnswersTheAddresses()
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var created = Assert.Single(_harness.Cloud.Instances.Values);
        Assert.NotNull(result.Value);
        Assert.Equal(created.Id, result.Value.ProvisioningRef);
        Assert.Equal(created.PublicIp, result.Value.IpAddress);
        Assert.Equal(created.PublicIpv6, result.Value.Ipv6Address);
        Assert.Null(result.Value.GeneratedPassword);
        Assert.True(result.Value.SshKeyOnly);
        Assert.Equal("ACTIVE", created.Status);
        Assert.Equal(FakeOvhcloud.Region, created.Region);
        Assert.Equal(FakeOvhcloud.SmallFlavorId, created.FlavorId);
        Assert.Equal(FakeOvhcloud.UbuntuImageId, created.ImageId);
    }

    /// <summary>
    /// The create body carries the documented members and the client's key in cloud-init user data, and never the root
    /// password.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_Body_HoldsTheKeyAndNeverThePassword()
    {
        await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var post = Assert.Single(_harness.Cloud.Requests, request => request.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(post.Body);
        Assert.Equal("web-0142", body.RootElement.GetProperty("name").GetString());
        Assert.Equal(FakeOvhcloud.Region, body.RootElement.GetProperty("region").GetString());
        Assert.Equal(FakeOvhcloud.SmallFlavorId, body.RootElement.GetProperty("flavorId").GetString());
        Assert.Equal(FakeOvhcloud.UbuntuImageId, body.RootElement.GetProperty("imageId").GetString());
        Assert.Contains(ProviderHarness.SampleKey, body.RootElement.GetProperty("userData").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.SamplePassword, post.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A retry after a lost answer finds the instance by its name and answers AlreadyApplied with the same reference, so
    /// the platform is asked to create only once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_RetryAfterLostAnswer_DoesNotCreateTwice()
    {
        var first = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var retry = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(first.Value?.ProvisioningRef, retry.Value?.ProvisioningRef);
        Assert.True(retry.Value?.SshKeyOnly);
        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
        Assert.Single(_harness.Cloud.Instances);
    }

    /// <summary>
    /// The SDK's check that a create with an SSH key reports the server as reachable by that key only passes, for the
    /// create and for its repeat.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_SdkContract_ReportsSshKeyOnly()
    {
        await VirtualServerContract.AssertSshKeyOnlyIsReportedAsync(_harness.Provider, ProviderHarness.Create());
    }

    /// <summary>
    /// The SDK's idempotency check of the create passes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_SdkContract_IsIdempotent()
    {
        await VirtualServerContract.AssertCreateIsIdempotentAsync(_harness.Provider, ProviderHarness.Create());

        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
    }

    /// <summary>
    /// A retry that finds the earlier instance still being built throws as unsettled, so the service stays pending, and
    /// creates nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_EarlierAttemptStillBuilding_ThrowsAndCreatesNothing()
    {
        _harness.Cloud.AddInstance("web-0142", "BUILD");

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
    }

    /// <summary>
    /// Two instances under the name make it ambiguous: the create is refused as NameInvalid and nothing is created.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_TwoInstancesHoldTheName_RefusesNameInvalid()
    {
        _harness.Cloud.AddInstance("web-0142");
        _harness.Cloud.AddInstance("web-0142");

        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Equal(0, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
    }

    /// <summary>
    /// A flavor out of stock and a flavor beyond the project's quota are capacity refusals (LimitReached), decided from the
    /// documented <c>available</c> and <c>quota</c> members before anything is created.
    /// </summary>
    /// <param name="plan">The plan name.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("c3-4")]
    [InlineData("r3-64")]
    public async Task CreateServer_NoCapacityOrQuota_RefusesLimitReached(string plan)
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(plan: plan), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
        Assert.Equal(0, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
    }

    /// <summary>
    /// A quota refusal the platform gives only at the create itself is not a documented clear answer, so it is thrown:
    /// the service stays pending, the platform's text is not repeated, and a retry is safe because it is keyed on the name.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_PlatformRefusesAtCreate_ThrowsWithoutThePlatformText()
    {
        _harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeOvhcloud.Error(HttpStatusCode.BadRequest, "Client::BadRequest", "Quota exceeded for owner@example.test")
            : null;

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain("Quota exceeded", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(_harness.Cloud.Instances);
    }

    /// <summary>
    /// A plan the region does not have, and a Windows flavor, are PackageUnknown.
    /// </summary>
    /// <param name="plan">The plan name.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("z9-999")]
    [InlineData("win-b3-8")]
    public async Task CreateServer_UnknownPlan_RefusesPackageUnknown(string plan)
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(plan: plan), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(_harness.Cloud.Instances);
    }

    /// <summary>
    /// An unknown image, an image of another region and an inactive image are ImageUnknown.
    /// </summary>
    /// <param name="image">The image id.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b99")]
    [InlineData("5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b04")]
    [InlineData("5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b03")]
    public async Task CreateServer_ImageNotInstallable_RefusesImageUnknown(string image)
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(image: image), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Empty(_harness.Cloud.Instances);
    }

    /// <summary>
    /// Without an SSH key, or with a key that could add cloud-init directives, the create is refused before any call.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("ssh-ed25519 AAAA\nruncmd: [reboot]")]
    [InlineData("not a key")]
    public async Task CreateServer_MissingOrUnsafeKey_RefusesOtherAndSendsNothing(string? key)
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(sshKey: key), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(_harness.Cloud.Requests);
    }

    /// <summary>
    /// A name that is not a lower case host name label is refused before any call.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("Web-0142")]
    [InlineData("-web")]
    [InlineData("web_0142")]
    public async Task CreateServer_BadName_RefusesNameInvalid(string name)
    {
        var result = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(name: name), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Empty(_harness.Cloud.Requests);
    }

    /// <summary>
    /// Without a region setting the create is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_NoRegionSetting_RefusesOther()
    {
        var harness = new ProviderHarness(null);

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// When the platform cannot be reached the create throws as unreachable, so the host keeps the service pending and
    /// never reports it active.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_PlatformUnreachable_ThrowsSoTheServiceStaysPending()
    {
        _harness.Cloud.Override = _ => throw new HttpRequestException("connect to eu.api.ovh.com:443 failed");

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.Unreachable, thrown.Kind);
        Assert.DoesNotContain("eu.api.ovh.com", thrown.Message, StringComparison.Ordinal);
        Assert.Null(thrown.InnerException);
    }

    /// <summary>
    /// The new instance not coming up within the wait throws as unsettled; the retry then finds it by name.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateServer_InstanceSlowToComeUp_ThrowsAndTheRetryFindsIt()
    {
        _harness.Cloud.ChangeReads = 1000;

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
        Assert.Equal(OvhcloudApiFailureKind.Unsettled, thrown.Kind);

        var instance = Assert.Single(_harness.Cloud.Instances.Values);
        instance.Status = "ACTIVE";
        instance.Settles = null;
        var retry = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(instance.Id, retry.Value?.ProvisioningRef);
        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Post, "/instance"));
    }
}
