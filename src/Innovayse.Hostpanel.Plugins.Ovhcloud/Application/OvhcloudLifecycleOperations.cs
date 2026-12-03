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
/// Create, terminate and rebuild. A create is keyed on the instance name, which the host chose and stored before the first
/// call: the Public Cloud API (version 1.0) has no tag or label on an instance, so the name in the region of the settings
/// is the only key there is. An instance that holds the name is the earlier attempt and is answered <c>AlreadyApplied</c>;
/// two instances under the name make it ambiguous and the create is refused. A terminate really deletes the instance,
/// because OVHcloud bills it until it is gone, and an instance is only treated as gone when the platform itself answers
/// that it does not exist.
/// </summary>
internal sealed class OvhcloudLifecycleOperations
{
    /// <summary>
    /// The operating system family of the flavors and images the plugin offers.
    /// </summary>
    public const string LinuxOsType = "linux";

    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances; a rebuild is refused for a suspended one and a deleted one loses its marks.
    /// </summary>
    private readonly IOvhcloudMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public OvhcloudLifecycleOperations(ILogger logger, IOvhcloudMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Creates an instance, or finds the one an earlier attempt created.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">The create.</param>
    /// <param name="region">The region from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance with its public addresses, or a refusal: <c>NameInvalid</c> for a name the plugin does not accept or
    /// one that two instances hold, <c>PackageUnknown</c>, <c>ImageUnknown</c>, <c>LimitReached</c> for a flavor that is
    /// out of stock or beyond the project's quota, and <c>Other</c> for a missing region or a missing or malformed SSH
    /// key. The platform has no root password, so the answer is marked <c>SshKeyOnly</c> and carries no generated password;
    /// the README says how a client reaches the server.
    /// </returns>
    /// <exception cref="OvhcloudApiException">
    /// The platform answered something that leaves the outcome unknown, the new instance did not come up in time, or the
    /// instance of an earlier attempt is still being built. The service then stays pending.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IOvhcloudApi api,
        VirtualServerCreateContext context,
        string? region,
        CancellationToken ct)
    {
        if (!OvhcloudNames.IsValid(context.Name))
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        if (string.IsNullOrWhiteSpace(context.Plan.Name))
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (string.IsNullOrWhiteSpace(context.ImageId))
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        // A Linux image of the platform has no root password and the API cannot set one, so the SSH key is the only way
        // into the new server: a create without one would sell a server nobody can log in to.
        if (context.SshPublicKey is not { } key || !OvhcloudSshKeys.IsValid(key))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (region is null || !OvhcloudRegions.IsValid(region))
        {
            return Refused(PanelRefusalReason.Other);
        }

        var existing = await api.ListInstancesAsync(region, ct);
        if (existing.Failure is { } lookup)
        {
            return Refused(OvhcloudErrors.ToRefusal(lookup));
        }

        var holders = existing.Value
            .Where(instance => instance.Name == context.Name && instance.Status != OvhcloudInstanceStatus.Deleted)
            .ToList();
        if (holders.Count > 0)
        {
            return EarlierAttempt(holders);
        }

        var flavors = await api.ListFlavorsAsync(region, ct);
        if (flavors.Failure is { } flavorFailure)
        {
            return Refused(OvhcloudErrors.ToRefusal(flavorFailure));
        }

        var flavor = flavors.Value.FirstOrDefault(
            candidate => candidate.Name == context.Plan.Name && candidate.OsType == LinuxOsType && candidate.Region == region);
        if (flavor is null)
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (!flavor.CanOrder)
        {
            return Refused(PanelRefusalReason.LimitReached);
        }

        var image = await api.GetImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == OvhcloudFailure.NotFound
                ? Refused(PanelRefusalReason.ImageUnknown)
                : Refused(OvhcloudErrors.ToRefusal(imageFailure));
        }

        if (image.Value.Region != region || !image.Value.IsActive)
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        var created = await api.CreateInstanceAsync(
            new OvhcloudNewInstance(context.Name, region, flavor.Id, image.Value.Id, OvhcloudUserData.ForKey(key)),
            ct);
        if (created.Failure is { } failure)
        {
            return Refused(OvhcloudErrors.ToRefusal(failure));
        }

        _logger.LogInformation("OVHcloud instance created for service {ServiceId}.", context.Service.ServiceId);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(Described(created.Value));
    }

    /// <summary>
    /// Deletes an instance for good.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the instance was deleted now, <c>AlreadyApplied</c> when the platform holds no such instance
    /// (or the host never got a reference), <c>Refused</c> when the platform refused and the instance is still there.
    /// </returns>
    /// <exception cref="OvhcloudApiException">
    /// The platform answered something that leaves the outcome unknown, or still holds the instance after the wait.
    /// </exception>
    public async Task<PanelActionResult> TerminateAsync(IOvhcloudApi api, PanelService service, CancellationToken ct)
    {
        if (!OvhcloudReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteInstanceAsync(id, ct);
        if (deleted.Failure is { } failure)
        {
            if (failure != OvhcloudFailure.NotFound)
            {
                return PanelActionResult.Refused(OvhcloudErrors.ToRefusal(failure));
            }

            await _marks.ClearAsync(id, ct);
            return PanelActionResult.AlreadyDone();
        }

        await _marks.ClearAsync(id, ct);
        _logger.LogInformation("OVHcloud instance of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Reinstalls an instance from an image, erasing its disk. The platform's reinstall takes the image only (the body
    /// <c>cloud.ProjectInstanceReinstallCreation</c> of <c>POST /cloud/project/{serviceName}/instance/{instanceId}/reinstall</c>
    /// in https://eu.api.ovh.com/v1/cloud.json has the single property <c>imageId</c>): it sets no root password and takes
    /// no new SSH key or user data, so the key of the create stays the way in, and the SSH key of the context is ignored,
    /// as the SDK allows for a platform that cannot install one.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">The instance and the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A password answer that holds no generated password and is marked <c>SshKeyOnly</c>, so the host drops the root
    /// password it sent instead of keeping one that was never applied; <c>NotFound</c>, <c>AccessDenied</c> for a suspended instance,
    /// or <c>ImageUnknown</c> for an image that is not active in the instance's region.
    /// </returns>
    /// <exception cref="OvhcloudApiException">
    /// The platform answered something that leaves the outcome unknown, the instance is changing state, or it did not show
    /// the reinstall in time.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
        IOvhcloudApi api,
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        var loaded = await OvhcloudInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return OvhcloudInstanceAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, OvhcloudMark.Suspended, ct))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        if (string.IsNullOrWhiteSpace(context.ImageId))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown);
        }

        OvhcloudInstanceAccess.RequireSettled(instance);
        var image = await api.GetImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == OvhcloudFailure.NotFound
                ? ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown)
                : OvhcloudInstanceAccess.ValueFor<VirtualServerRootPassword>(imageFailure);
        }

        if (image.Value.Region != instance.Region || !image.Value.IsActive)
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown);
        }

        var rebuilt = await api.ReinstallAsync(instance.Id, image.Value.Id, ct);
        if (rebuilt.Failure is { } failure)
        {
            return OvhcloudInstanceAccess.ValueFor<VirtualServerRootPassword>(failure);
        }

        _logger.LogInformation("OVHcloud instance of service {ServiceId} reinstalled.", context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null) { SshKeyOnly = true });
    }

    /// <summary>
    /// Builds a refused create.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Describes an instance the way the host stores a virtual server.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The reference and the public addresses the platform knows, marked as reached by SSH key only; no password.</returns>
    private static VirtualServerInstance Described(OvhcloudInstance instance)
    {
        return new VirtualServerInstance(instance.Id, instance.Ipv4Address, instance.Ipv6Address, null) { SshKeyOnly = true };
    }

    /// <summary>
    /// Answers a create that found instances under its name.
    /// </summary>
    /// <param name="holders">The instances that hold the name; at least one.</param>
    /// <returns><c>AlreadyApplied</c> with the reference of the one instance, or <c>NameInvalid</c> when there are several.</returns>
    /// <exception cref="OvhcloudApiException">
    /// The earlier instance is still being built or is in a state the plugin does not act on, so its address and state
    /// are not final and the host has to ask again; the service stays pending meanwhile.
    /// </exception>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> EarlierAttempt(
        IReadOnlyList<OvhcloudInstance> holders)
    {
        if (holders.Count > 1)
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        OvhcloudInstanceAccess.RequireSettled(holders[0]);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(Described(holders[0]));
    }
}
