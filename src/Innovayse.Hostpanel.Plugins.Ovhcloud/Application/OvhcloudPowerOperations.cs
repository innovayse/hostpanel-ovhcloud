using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Start and stop read the state first, so an instance already in the wanted
/// state answers <c>AlreadyApplied</c> and a repeat is safe. OVHcloud has no suspension of its own for a Public Cloud
/// instance, so a suspend sets the suspended mark in the plugin store and powers the instance off; start, reboot, rebuild
/// and plan change are refused while the mark is set. A stopped instance is still billed by OVHcloud.
/// </summary>
internal sealed class OvhcloudPowerOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances.
    /// </summary>
    private readonly IOvhcloudMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public OvhcloudPowerOperations(ILogger logger, IOvhcloudMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Powers an instance on.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c>, or <c>Refused</c> with <c>AccessDenied</c> for a suspended instance.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    public async Task<PanelActionResult> StartAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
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
        if (instance.Status == OvhcloudInstanceStatus.Running)
        {
            return PanelActionResult.AlreadyDone();
        }

        var started = await api.StartAsync(instance.Id, ct);
        return OvhcloudInstanceAccess.ActionFor(started, PanelActionResult.Done());
    }

    /// <summary>
    /// Powers an instance off.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    public async Task<PanelActionResult> StopAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ActionFor(missing);
        }

        return await StopLoadedAsync(api, loaded.Value, ct);
    }

    /// <summary>
    /// Restarts a running instance.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>NotFound</c>, <c>Refused</c> with <c>AccessDenied</c> for a suspended instance, or with
    /// <c>Other</c> for an instance that is off.
    /// </returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    public async Task<PanelActionResult> RebootAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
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
        if (instance.Status != OvhcloudInstanceStatus.Running)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var rebooted = await api.RebootAsync(instance.Id, ct);
        return OvhcloudInstanceAccess.ActionFor(rebooted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends an instance: the mark first, so a retry after a lost answer never lets the client start it, then the power.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c> when it was marked and off, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    public async Task<PanelActionResult> SuspendAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        var wasMarked = await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct);
        await _marks.SetAsync(instance.Id, OvhcloudMark.Suspended, true, ct);
        var stopped = await StopLoadedAsync(api, instance, ct);
        if (stopped.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied))
        {
            return stopped;
        }

        _logger.LogInformation("OVHcloud instance of service {ServiceId} suspended.", service.ServiceId);
        return wasMarked && stopped.Outcome == PanelOperationOutcome.AlreadyApplied
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Done();
    }

    /// <summary>
    /// Lifts a suspension. The instance is not powered on; the host starts it.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c> when it was not marked, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown.</exception>
    public async Task<PanelActionResult> UnsuspendAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ActionFor(missing);
        }

        var id = loaded.Value.Id;
        if (!await _marks.IsSetAsync(id, OvhcloudMark.Suspended, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        await _marks.SetAsync(id, OvhcloudMark.Suspended, false, ct);
        _logger.LogInformation("OVHcloud instance of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Powers off an instance that has been read.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="instance">The instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    private static async Task<PanelActionResult> StopLoadedAsync(
        IOvhcloudApi api,
        OvhcloudInstance instance,
        CancellationToken ct)
    {
        OvhcloudInstanceAccess.RequireSettled(instance);
        if (instance.Status == OvhcloudInstanceStatus.Stopped)
        {
            return PanelActionResult.AlreadyDone();
        }

        var stopped = await api.StopAsync(instance.Id, ct);
        return OvhcloudInstanceAccess.ActionFor(stopped, PanelActionResult.Done());
    }
}
