using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Application;

/// <summary>
/// Terminate, rebuild, plan change and root password reset.
/// </summary>
public sealed class OvhcloudLifecycleTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// A terminate deletes the instance, waits until it is gone and clears its marks.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateServer_Existing_DeletesAndWaitsUntilGone()
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        await _harness.MarkAsync(instance, OvhcloudMark.Suspended);

        var result = await _harness.Provider.TerminateServerAsync(Terminate(instance.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(_harness.Cloud.Instances);
        Assert.False(await _harness.IsMarkedAsync(instance, OvhcloudMark.Suspended));
    }

    /// <summary>
    /// Deleting an instance that is already gone is a success (AlreadyApplied), decided from the platform's own 404.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateServer_AlreadyGone_IsAlreadyApplied()
    {
        var result = await _harness.Provider.TerminateServerAsync(
            Terminate("00000000-0000-4000-8000-000000000000"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(1, _harness.Cloud.Count(HttpMethod.Delete, "/instance/00000000-0000-4000-8000-000000000000"));
    }

    /// <summary>
    /// A 404 that is not the platform's own (a proxy's page) leaves the outcome unknown: it is thrown, never taken as gone.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateServer_ProxyNotFound_IsThrownNotAlreadyApplied()
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        _harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("<html>not found</html>") }
            : null;

        await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.TerminateServerAsync(Terminate(instance.Id), CancellationToken.None));

        Assert.Single(_harness.Cloud.Instances);
    }

    /// <summary>
    /// A reference that is not an instance id is AlreadyApplied without a call: the host never got a server.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateServer_NotAReference_IsAlreadyAppliedWithoutACall()
    {
        var result = await _harness.Provider.TerminateServerAsync(Terminate("../../me"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(_harness.Cloud.Requests);
    }

    /// <summary>
    /// The SDK's idempotency check of the terminate passes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TerminateServer_SdkContract_IsIdempotent()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        await VirtualServerContract.AssertTerminateIsIdempotentAsync(_harness.Provider, Terminate(instance.Id));
    }

    /// <summary>
    /// A rebuild reinstalls the image, waits until the instance has been seen rebuilding and runs again, and answers no
    /// generated password.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebuildServer_KnownImage_ReinstallsAndWaits()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.RebuildServerAsync(Rebuild(instance.Id, FakeOvhcloud.DebianImageId), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.True(result.Value?.SshKeyOnly);
        Assert.Equal(FakeOvhcloud.DebianImageId, instance.ImageId);
        Assert.Equal("ACTIVE", instance.Status);
        var reinstall = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/reinstall", StringComparison.Ordinal));
        Assert.Equal("{\"imageId\":\"" + FakeOvhcloud.DebianImageId + "\"}", reinstall.Body);
    }

    /// <summary>
    /// The reinstall call takes no SSH key, so a key sent with the rebuild is ignored and the body holds the image only.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebuildServer_WithSshKey_IgnoresKeyAndSendsImageOnly()
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        var context = Rebuild(instance.Id, FakeOvhcloud.DebianImageId) with { SshPublicKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIPlaceholderKeyForTests user@example" };

        var result = await _harness.Provider.RebuildServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var reinstall = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/reinstall", StringComparison.Ordinal));
        Assert.Equal("{\"imageId\":\"" + FakeOvhcloud.DebianImageId + "\"}", reinstall.Body);
    }

    /// <summary>
    /// The platform never applies the root password of a rebuild, so the answer says the server is reached by SSH key only
    /// (the host then drops the password it sent) and neither the request nor the log holds that password.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebuildServer_PasswordNeverApplied_IsAnsweredSshKeyOnlyAndNeverSent()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.RebuildServerAsync(Rebuild(instance.Id, FakeOvhcloud.DebianImageId), CancellationToken.None);

        Assert.True(result.Value?.SshKeyOnly);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.All(_harness.Cloud.Requests, request => Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Body, StringComparison.Ordinal));
        Assert.DoesNotContain(_harness.Log.Lines, line => line.Contains(ProviderHarness.SamplePassword, StringComparison.Ordinal));
        VirtualServerContract.AssertHidesSecrets(result, ProviderHarness.SamplePassword);
    }

    /// <summary>
    /// A rebuild from an image the region does not have is ImageUnknown and reinstalls nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebuildServer_UnknownImage_RefusesImageUnknown()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.RebuildServerAsync(
            Rebuild(instance.Id, "5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b99"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.DoesNotContain(_harness.Cloud.Requests, request => request.Path.EndsWith("/reinstall", StringComparison.Ordinal));
    }

    /// <summary>
    /// A suspended instance is not rebuilt.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RebuildServer_Suspended_RefusesAccessDenied()
    {
        var instance = _harness.Cloud.AddInstance("web-1", "SHUTOFF");
        await _harness.MarkAsync(instance, OvhcloudMark.Suspended);

        var result = await _harness.Provider.RebuildServerAsync(Rebuild(instance.Id, FakeOvhcloud.DebianImageId), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A plan change resizes to the flavor of the same name in the instance's region, and a repeat is AlreadyApplied.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePlan_LargerFlavor_ResizesAndARepeatIsAlreadyApplied()
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        var context = ChangePlan(instance.Id, "b3-16");

        var first = await _harness.Provider.ChangePlanAsync(context, CancellationToken.None);
        var second = await _harness.Provider.ChangePlanAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(FakeOvhcloud.LargeFlavorId, instance.FlavorId);
    }

    /// <summary>
    /// A flavor with a smaller disk is refused before any resize, because the platform cannot move to it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePlan_SmallerDisk_RefusesOther()
    {
        var instance = _harness.Cloud.AddInstance("web-1", flavorId: FakeOvhcloud.LargeFlavorId);

        var result = await _harness.Provider.ChangePlanAsync(ChangePlan(instance.Id, "b3-8"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.DoesNotContain(_harness.Cloud.Requests, request => request.Path.EndsWith("/resize", StringComparison.Ordinal));
    }

    /// <summary>
    /// A plan the region does not have is PackageUnknown.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePlan_UnknownPlan_RefusesPackageUnknown()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var result = await _harness.Provider.ChangePlanAsync(ChangePlan(instance.Id, "z9-999"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
    }

    /// <summary>
    /// The platform has no root password reset: a known instance answers NotSupported, an unknown one NotFound, and the
    /// password is never sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ResetRootPassword_AnyInstance_IsNotSupportedAndSendsNothing()
    {
        var instance = _harness.Cloud.AddInstance("web-1");

        var known = await _harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service(instance.Id), "New-pass-5521"),
            CancellationToken.None);
        var unknown = await _harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.OnUnknown().Service, "New-pass-5521"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, known.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.DoesNotContain(_harness.Cloud.Requests, request => request.Body.Contains("New-pass-5521", StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds a terminate.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(string reference)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "cancelled");
    }

    /// <summary>
    /// Builds a rebuild.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="image">The image id.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRebuildContext Rebuild(string reference, string image)
    {
        return new VirtualServerRebuildContext(ProviderHarness.Server(), ProviderHarness.Service(reference), image, ProviderHarness.SamplePassword);
    }

    /// <summary>
    /// Builds a plan change.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="plan">The plan name.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext ChangePlan(string reference, string plan)
    {
        return new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.Service(reference), new PanelPackage(plan));
    }
}
