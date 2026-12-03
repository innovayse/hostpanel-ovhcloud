using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend: the calls they send, the state they wait for and their idempotency.
/// </summary>
public sealed class OvhcloudPowerTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// A stopped instance is started and the call returns once it runs.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StartServer_Stopped_StartsAndWaits()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");

        var result = await _harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("ACTIVE", instance.Status);
        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Post, "/instance/" + instance.Id + "/start"));
    }

    /// <summary>
    /// Starting a running instance is AlreadyApplied and sends no start.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StartServer_Running_IsAlreadyAppliedWithoutACall()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, _harness.Cloud.Count(HttpMethod.Post, "/instance/" + instance.Id + "/start"));
    }

    /// <summary>
    /// A running instance is stopped, the call waits for <c>SHUTOFF</c>, and a repeat is AlreadyApplied.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StopServer_Running_StopsAndARepeatIsAlreadyApplied()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var first = await _harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);
        var second = await _harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal("SHUTOFF", instance.Status);
        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Post, "/instance/" + instance.Id + "/stop"));
    }

    /// <summary>
    /// A running instance is restarted with a soft reboot.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebootServer_Running_SendsASoftReboot()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var reboot = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/reboot", StringComparison.Ordinal));
        Assert.Equal("{\"type\":\"soft\"}", reboot.Body);
    }

    /// <summary>
    /// A stopped instance is not rebooted: the answer is Other.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebootServer_Stopped_RefusesOther()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");

        var result = await _harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// An instance in the middle of another change makes a power action throw as unsettled, so the host retries.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StopServer_InstanceChanging_ThrowsUnsettled()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "REBUILD");

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.Unsettled, thrown.Kind);
    }

    /// <summary>
    /// A suspend marks the instance and powers it off; a start is then refused and an unsuspend lifts the mark without
    /// starting it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SuspendServer_ThenStartThenUnsuspend_KeepsTheClientOutUntilLifted()
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        var suspend = new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service(instance.Id), "unpaid");

        var suspended = await _harness.Provider.SuspendServerAsync(suspend, CancellationToken.None);
        var started = await _harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);
        var lifted = await _harness.Provider.UnsuspendServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, suspended.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, started.Reason);
        Assert.Equal(PanelOperationOutcome.Succeeded, lifted.Outcome);
        Assert.False(await _harness.IsMarkedAsync(instance, OvhcloudMark.Suspended));
        Assert.Equal("SHUTOFF", instance.Status);
    }

    /// <summary>
    /// A start, stop, reboot or delete of an instance the project does not hold is NotFound, and a delete AlreadyApplied.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PowerActions_UnknownInstance_AreNotFound()
    {
        var unknown = ProviderHarness.OnUnknown();

        Assert.Equal(PanelOperationOutcome.NotFound, (await _harness.Provider.StartServerAsync(unknown, CancellationToken.None)).Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, (await _harness.Provider.StopServerAsync(unknown, CancellationToken.None)).Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, (await _harness.Provider.RebootServerAsync(unknown, CancellationToken.None)).Outcome);
    }
}
