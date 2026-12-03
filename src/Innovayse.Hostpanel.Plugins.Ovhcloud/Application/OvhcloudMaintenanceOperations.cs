using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application;

/// <summary>
/// Plan change and root password reset. A plan change is the platform's resize, which moves the instance to a flavor of
/// its region. The Public Cloud API has no call that sets or resets the root password of an instance (its rescue mode
/// boots another system and is not a reset), so a reset of a known instance answers <c>NotSupported</c>.
/// </summary>
internal sealed class OvhcloudMaintenanceOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances; a suspended one is not moved.
    /// </summary>
    private readonly IOvhcloudMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public OvhcloudMaintenanceOperations(ILogger logger, IOvhcloudMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Moves an instance to another flavor of its region.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">The instance and the plan name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for an instance already on the plan, <c>NotFound</c>, or <c>Refused</c>:
    /// <c>AccessDenied</c> for a suspended instance, <c>PackageUnknown</c> for a plan the region does not have, and
    /// <c>Other</c> for a flavor with a smaller disk, which the platform cannot move to.
    /// </returns>
    /// <exception cref="OvhcloudApiException">
    /// The outcome is unknown, the instance is changing state, or it did not settle on the flavor in time.
    /// </exception>
    public async Task<PanelActionResult> ChangePlanAsync(
        IOvhcloudApi api,
        PanelChangePackageContext context,
        CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        OvhcloudInstanceAccess.RequireSettled(instance);
        var flavors = await api.ListFlavorsAsync(instance.Region, ct);
        if (flavors.Failure is { } flavorFailure)
        {
            return PanelActionResult.Refused(OvhcloudErrors.ToRefusal(flavorFailure));
        }

        var regional = flavors.Value.Where(flavor => flavor.Region == instance.Region).ToList();
        var current = regional.FirstOrDefault(flavor => flavor.Id == instance.FlavorId);
        var target = regional.FirstOrDefault(
            flavor => flavor.Name == context.Package.Name && flavor.OsType == OvhcloudLifecycleOperations.LinuxOsType);
        if (target is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        if (target.Id == instance.FlavorId)
        {
            return PanelActionResult.AlreadyDone();
        }

        // The platform resizes to a flavor with at least the disk of the current one only; a smaller disk is refused here
        // so nothing is sent that the platform would reject after the instance went down.
        if (current is not null && target.DiskGigabytes < current.DiskGigabytes)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        if (!target.CanOrder)
        {
            return PanelActionResult.Refused(PanelRefusalReason.LimitReached);
        }

        var resized = await api.ResizeAsync(instance.Id, target.Id, ct);
        if (resized.Failure is { } failure)
        {
            return OvhcloudInstanceAccess.ActionFor(failure);
        }

        _logger.LogInformation("OVHcloud instance of service {ServiceId} moved to another plan.", context.Service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Answers a root password reset: the platform has no call for it.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">The instance and the password, which is never sent anywhere.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for an unknown instance, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome of the read is unknown.</exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        IOvhcloudApi api,
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, context.Service, ct);
        return loaded.Failure is { } missing
            ? OvhcloudInstanceAccess.ValueFor<VirtualServerRootPassword>(missing)
            : ValueResult<VirtualServerRootPassword, PanelRefusalReason>.NotSupported();
    }
}
