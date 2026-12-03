using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Application;

/// <summary>
/// The catalogue, usage, console, listing and connection test.
/// </summary>
public sealed class OvhcloudReadTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// The plans are the Linux flavors of the configured region that are in stock, by name, with their sizes in bytes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPlans_Region_ListsTheLinuxFlavorsInStock()
    {
        var result = await _harness.Provider.ListPlansAsync(Catalog(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Equal(new[] { "b3-16", "b3-8", "r3-64" }, result.Value.Select(plan => plan.Name).ToArray());
        var small = result.Value.Single(plan => plan.Name == "b3-8");
        Assert.Equal(2, small.CpuCores);
        Assert.Equal(8L * 1024 * 1024 * 1024, small.MemoryBytes);
        Assert.Equal(50L * 1000 * 1000 * 1000, small.DiskBytes);
        var list = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/flavor", StringComparison.Ordinal));
        Assert.Equal(FakeOvhcloud.Region, list.Query["region"]);
    }

    /// <summary>
    /// The images are the active Linux images of the configured region.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListImages_Region_ListsTheActiveImages()
    {
        var result = await _harness.Provider.ListImagesAsync(Catalog(), CancellationToken.None);

        Assert.NotNull(result.Value);
        Assert.Equal(
            new[] { FakeOvhcloud.DebianImageId, FakeOvhcloud.UbuntuImageId },
            result.Value.Select(image => image.Id).ToArray());
        var list = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/image", StringComparison.Ordinal));
        Assert.Equal("linux", list.Query["osType"]);
    }

    /// <summary>
    /// The SDK's catalogue check passes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Catalog_SdkContract_IsWellFormed()
    {
        await VirtualServerContract.AssertCatalogIsWellFormedAsync(_harness.Provider, Catalog());
    }

    /// <summary>
    /// The usage holds the power state, the flavor's memory and disk and the outgoing traffic of the month.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetServerUsage_Running_ReportsWhatThePlatformKnows()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.NotNull(result.Value);
        Assert.Equal(VirtualServerPowerState.Running, result.Value.State);
        Assert.Equal(8L * 1024 * 1024 * 1024, result.Value.MemoryLimitBytes);
        Assert.Equal(50L * 1000 * 1000 * 1000, result.Value.DiskLimitBytes);
        Assert.Equal(1_234_567, result.Value.BandwidthUsedBytes);
        Assert.Null(result.Value.CpuPercent);
        Assert.Equal(ProviderHarness.Now, result.Value.ReadAt);
    }

    /// <summary>
    /// A suspended instance shows as suspended.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetServerUsage_Suspended_ShowsSuspended()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");
        await _harness.MarkAsync(instance, OvhcloudMark.Suspended);

        var result = await _harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value?.State);
    }

    /// <summary>
    /// A console session answers the VNC address, which prints masked and is never logged.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateConsoleSession_Running_AnswersTheMaskedAddress()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Contains("secret-console-token", result.Value.Url, StringComparison.Ordinal);
        Assert.Null(result.Value.ExpiresAt);
        VirtualServerContract.AssertHidesSecrets(result, result.Value.Url);
        Assert.DoesNotContain(_harness.Log.Lines, line => line.Contains("secret-console-token", StringComparison.Ordinal));
    }

    /// <summary>
    /// A stopped instance has no console: the answer is Other and nothing is opened.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreateConsoleSession_Stopped_RefusesOther()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");

        var result = await _harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.DoesNotContain(_harness.Cloud.Requests, request => request.Path.EndsWith("/vnc", StringComparison.Ordinal));
    }

    /// <summary>
    /// The listing holds every instance once, with its flavor name and its suspension, and the SDK's completeness check passes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListServers_Project_ListsEveryInstanceOnce()
    {
        var first = _harness.Cloud.AddInstance("web-1");
        var second = _harness.Cloud.AddInstance("web-2", flavorId: FakeOvhcloud.LargeFlavorId);
        await _harness.MarkAsync(second, OvhcloudMark.Suspended);

        var accounts = await VirtualServerContract.AssertListServersIsCompleteAsync(_harness.Provider, ProviderHarness.Server());

        Assert.Equal(2, accounts.Count);
        var listed = accounts.Single(account => account.ProvisioningRef == second.Id);
        Assert.Equal("web-2", listed.Domain);
        Assert.Equal("b3-16", listed.PackageName);
        Assert.Equal(PanelAccountStatus.Suspended, listed.Status);
        Assert.Equal(first.PublicIp, accounts.Single(account => account.ProvisioningRef == first.Id).IpAddress);
    }

    /// <summary>
    /// The connection test counts the instances, answers AuthenticationFailed for refused credentials and Unreachable for a
    /// platform that cannot be reached, without throwing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestServerConnection_EachOutcome_IsAnsweredNotThrown()
    {
        _harness.Cloud.AddInstance("web-1");
        var connected = await _harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);
        var refused = await _harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(consumerKey: "wrongConsumerKey")),
            CancellationToken.None);
        _harness.Cloud.Override = _ => throw new HttpRequestException("no route");
        var unreachable = await _harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, connected.Outcome);
        Assert.Equal(1, connected.AccountCount);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
        Assert.Equal(PanelConnectionOutcome.Unreachable, unreachable.Outcome);
    }

    /// <summary>
    /// A server record without a project id, or one that names a host other than an OVHcloud API, is not configured and
    /// sends nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestServerConnection_UnusableRecord_IsNotConfiguredAndSendsNothing()
    {
        var noProject = await _harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(projectId: null)),
            CancellationToken.None);
        var stranger = await _harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(host: "api.example.test")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, noProject.Outcome);
        Assert.Equal(PanelConnectionOutcome.NotConfigured, stranger.Outcome);
        Assert.Empty(_harness.Cloud.Requests);
        Assert.Equal(0, _harness.Transport.ClientsCreated);
    }

    /// <summary>
    /// A rate limit on a read is thrown as RateLimited, so the host retries later.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListPlans_RateLimited_Throws()
    {
        _harness.Cloud.Override = request => request.Path.EndsWith("/flavor", StringComparison.Ordinal)
            ? FakeOvhcloud.Error(HttpStatusCode.TooManyRequests, "Client::TooManyRequests")
            : null;

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.ListPlansAsync(Catalog(), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.RateLimited, thrown.Kind);
    }

    /// <summary>
    /// Builds the catalogue context of the sample server.
    /// </summary>
    /// <returns>The context.</returns>
    private static VirtualServerCatalogContext Catalog()
    {
        return new VirtualServerCatalogContext(ProviderHarness.Server());
    }
}
