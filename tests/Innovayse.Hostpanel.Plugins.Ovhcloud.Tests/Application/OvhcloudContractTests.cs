using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Application;

/// <summary>
/// The promises of the SDK's <see cref="VirtualServerContract"/>, checked against the provider and the fake platform.
/// </summary>
public sealed class OvhcloudContractTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// Start, stop, suspend, unsuspend and plan change are safe to repeat.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PowerAndPlan_SdkContract_AreIdempotent()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");
        var context = ProviderHarness.On(instance);

        await VirtualServerContract.AssertStartIsIdempotentAsync(_harness.Provider, context);
        await VirtualServerContract.AssertStopIsIdempotentAsync(_harness.Provider, context);
        await VirtualServerContract.AssertSuspendIsIdempotentAsync(
            _harness.Provider,
            new PanelSuspendContext(context.Server, context.Service, "unpaid"));
        await VirtualServerContract.AssertSuspendedServerIsNotStartedAsync(_harness.Provider, context);
        await VirtualServerContract.AssertUnsuspendIsIdempotentAsync(_harness.Provider, context);
        await VirtualServerContract.AssertChangePlanIsIdempotentAsync(
            _harness.Provider,
            new PanelChangePackageContext(context.Server, context.Service, new PanelPackage("b3-16")));
    }

    /// <summary>
    /// Every operation on an unknown server answers NotFound (a terminate AlreadyApplied).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownServer_SdkContract_IsNotFound()
    {
        await VirtualServerContract.AssertUnknownServerIsNotFoundAsync(
            _harness.Provider,
            ProviderHarness.OnUnknown(),
            new PanelPackage("b3-16"),
            FakeOvhcloud.DebianImageId);
    }

    /// <summary>
    /// The reads of a known server answer values, and the connection test answers.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reads_SdkContract_AnswerValues()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        await VirtualServerContract.AssertReadsAnswerValuesAsync(_harness.Provider, ProviderHarness.On(instance));
        await VirtualServerContract.AssertTestConnectionAnswersAsync(
            _harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()));
    }

    /// <summary>
    /// The contexts and results the plugin handles print without a credential, a password or a console address.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Results_SdkContract_HideSecrets()
    {
        var created = await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        VirtualServerContract.AssertHidesSecrets(
            ProviderHarness.Server(),
            FakeOvhcloud.ApplicationSecret,
            FakeOvhcloud.ConsumerKey);
        VirtualServerContract.AssertHidesSecrets(created, ProviderHarness.SamplePassword, FakeOvhcloud.ConsumerKey);
        Assert.DoesNotContain(
            _harness.Log.Lines,
            line => line.Contains(FakeOvhcloud.ApplicationSecret, StringComparison.Ordinal)
                || line.Contains(FakeOvhcloud.ConsumerKey, StringComparison.Ordinal)
                || line.Contains(ProviderHarness.SamplePassword, StringComparison.Ordinal));
    }
}
