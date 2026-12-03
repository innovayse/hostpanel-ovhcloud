using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application;

/// <summary>
/// Usage, console, catalogues, listing and connection test: the operations that change nothing on the platform.
/// </summary>
internal sealed class OvhcloudReadOperations
{
    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The marks of the instances; a suspended instance shows as suspended.
    /// </summary>
    private readonly IOvhcloudMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock the usage figures are stamped with.</param>
    /// <param name="marks">The marks of the instances.</param>
    public OvhcloudReadOperations(TimeProvider time, IOvhcloudMarks marks)
    {
        _time = time;
        _marks = marks;
    }

    /// <summary>
    /// Reads the figures of an instance: the power state, the memory and disk of its flavor, and the outgoing traffic of
    /// the month. The API reports no processor load and no memory or disk in use for an instance.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown.</exception>
    public async Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> UsageAsync(
        IOvhcloudApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ValueFor<VirtualServerUsage>(missing);
        }

        var instance = loaded.Value;
        var flavor = await api.GetFlavorAsync(instance.FlavorId, ct);
        if (flavor.Failure is { } flavorFailure && flavorFailure != OvhcloudFailure.NotFound)
        {
            return OvhcloudInstanceAccess.ValueFor<VirtualServerUsage>(flavorFailure);
        }

        var plan = flavor.Failure is null ? flavor.Value : null;
        var suspended = await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct);
        return ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(
                StateOf(instance, suspended),
                null,
                null,
                plan?.MemoryBytes,
                null,
                plan?.DiskBytes,
                instance.OutgoingTrafficBytes,
                null,
                _time.GetUtcNow()));
    }

    /// <summary>
    /// Opens a VNC console session on a running instance.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The address, which is a secret, <c>NotFound</c>, or <c>Refused</c>: <c>AccessDenied</c> for a suspended instance
    /// and <c>Other</c> for one that is off. The platform does not say when the address stops working.
    /// </returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the instance is changing state.</exception>
    public async Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> ConsoleAsync(
        IOvhcloudApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ValueFor<VirtualServerConsole>(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct))
        {
            return ValueResult<VirtualServerConsole, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        OvhcloudInstanceAccess.RequireSettled(instance);
        if (instance.Status != OvhcloudInstanceStatus.Running)
        {
            return ValueResult<VirtualServerConsole, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var console = await api.OpenConsoleAsync(instance.Id, ct);
        return console.Failure is { } failure
            ? OvhcloudInstanceAccess.ValueFor<VirtualServerConsole>(failure)
            : ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
                new VirtualServerConsole(console.Value.AbsoluteUri, null));
    }

    /// <summary>
    /// Lists the active Linux images of the region of the settings, every image once.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="region">The region from the settings, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images, or <c>Refused</c> with <c>Other</c> when no valid region is set.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown.</exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        IOvhcloudApi api,
        string? region,
        CancellationToken ct)
    {
        if (region is null || !OvhcloudRegions.IsValid(region))
        {
            return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var images = await api.ListImagesAsync(region, ct);
        if (images.Failure is { } failure)
        {
            return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(OvhcloudErrors.ToRefusal(failure));
        }

        IReadOnlyList<VirtualServerImage> listed = images.Value
            .Where(image => image.IsActive && image.Region == region && !string.IsNullOrEmpty(image.Id))
            .DistinctBy(image => image.Id)
            .OrderBy(image => image.Name, StringComparer.Ordinal)
            .Select(image => new VirtualServerImage(image.Id, image.Name))
            .ToList();
        return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(listed);
    }

    /// <summary>
    /// Lists the Linux flavors of the region of the settings that are in stock, every plan once.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="region">The region from the settings, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans, or <c>Refused</c> with <c>Other</c> when no valid region is set.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown.</exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        IOvhcloudApi api,
        string? region,
        CancellationToken ct)
    {
        if (region is null || !OvhcloudRegions.IsValid(region))
        {
            return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var flavors = await api.ListFlavorsAsync(region, ct);
        if (flavors.Failure is { } failure)
        {
            return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(OvhcloudErrors.ToRefusal(failure));
        }

        IReadOnlyList<VirtualServerPlan> listed = flavors.Value
            .Where(flavor => flavor.Available && flavor.Region == region && flavor.OsType == OvhcloudLifecycleOperations.LinuxOsType
                && !string.IsNullOrEmpty(flavor.Name))
            .DistinctBy(flavor => flavor.Name)
            .OrderBy(flavor => flavor.Name, StringComparer.Ordinal)
            .Select(flavor => new VirtualServerPlan(flavor.Name, flavor.Vcpus, flavor.MemoryBytes, flavor.DiskBytes))
            .ToList();
        return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(listed);
    }

    /// <summary>
    /// Lists every instance of the project, in every region, as one page: the API answers the whole list in one answer and
    /// has no paging.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="cursor">The cursor; the plugin issues none, so any value is answered with an empty last page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or <c>Refused</c>.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown.</exception>
    public async Task<PanelAccountListResult> ListServersAsync(IOvhcloudApi api, string? cursor, CancellationToken ct)
    {
        if (cursor is not null)
        {
            return PanelAccountListResult.Page([], null);
        }

        var instances = await api.ListInstancesAsync(null, ct);
        if (instances.Failure is { } failure)
        {
            return PanelAccountListResult.Refused(OvhcloudErrors.ToRefusal(failure));
        }

        var flavors = await api.ListFlavorsAsync(null, ct);
        if (flavors.Failure is { } flavorFailure)
        {
            return PanelAccountListResult.Refused(OvhcloudErrors.ToRefusal(flavorFailure));
        }

        var names = flavors.Value
            .GroupBy(flavor => flavor.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Name, StringComparer.Ordinal);
        var accounts = new List<PanelAccount>();
        foreach (var instance in instances.Value.Where(instance => instance.Status != OvhcloudInstanceStatus.Deleted))
        {
            var suspended = await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct);
            accounts.Add(
                new PanelAccount(
                    instance.Id,
                    instance.Name,
                    suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
                    names.GetValueOrDefault(instance.FlavorId),
                    null)
                {
                    IpAddress = instance.Ipv4Address,
                });
        }

        return PanelAccountListResult.Page(accounts, null);
    }

    /// <summary>
    /// Checks that the credentials can read the project. Never throws for a platform that cannot be reached.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Connected</c> with the number of instances, <c>AuthenticationFailed</c> when the credentials are refused, and
    /// <c>Unreachable</c> otherwise (a project the platform does not know answers 404).
    /// </returns>
    /// <exception cref="InvalidOperationException">The platform's failure is a value this code does not handle.</exception>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(IOvhcloudApi api, CancellationToken ct)
    {
        try
        {
            var listed = await api.ListInstancesAsync(null, ct);
            return listed.Failure switch
            {
                null => PanelConnectionTestResult.Connected(null, listed.Value.Count),
                OvhcloudFailure.AccessDenied => PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed),
                OvhcloudFailure.NotFound => PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable),
                _ => throw new InvalidOperationException("The failure is a value this code does not handle."),
            };
        }
        catch (OvhcloudApiException)
        {
            // Every transport fault, deadline and unusable answer is an OvhcloudApiException: it is the answer asked for.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>
    /// Gives the power state the host shows.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="suspended">Whether the host suspended it.</param>
    /// <returns>The state, or <see langword="null"/> for a state the plugin does not act on.</returns>
    private static VirtualServerPowerState? StateOf(OvhcloudInstance instance, bool suspended)
    {
        if (suspended)
        {
            return VirtualServerPowerState.Suspended;
        }

        return instance.Status switch
        {
            OvhcloudInstanceStatus.Running => VirtualServerPowerState.Running,
            OvhcloudInstanceStatus.Stopped => VirtualServerPowerState.Stopped,
            OvhcloudInstanceStatus.Changing => VirtualServerPowerState.Provisioning,
            OvhcloudInstanceStatus.Blocked or OvhcloudInstanceStatus.Deleted => null,
            _ => throw new InvalidOperationException("The status is a value this code does not handle."),
        };
    }
}
