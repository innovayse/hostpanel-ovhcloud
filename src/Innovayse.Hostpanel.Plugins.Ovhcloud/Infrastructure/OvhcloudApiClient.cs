using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// The client of one OVHcloud Public Cloud project, for the length of one operation. It builds each call, sends it through
/// <see cref="OvhcloudSender"/>, maps the answer to Domain types and, for a call that starts a change, waits through
/// <see cref="OvhcloudWaiter"/> until the change shows.
/// </summary>
internal sealed class OvhcloudApiClient : IOvhcloudApi
{
    /// <summary>
    /// Sends the signed calls.
    /// </summary>
    private readonly OvhcloudSender _sender;

    /// <summary>
    /// Waits for a change of state.
    /// </summary>
    private readonly OvhcloudWaiter _waiter;

    /// <summary>
    /// The Public Cloud project every path names.
    /// </summary>
    private readonly string _project;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to sign with.</param>
    /// <param name="time">The clock the deadlines, the time stamps and the waits are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public OvhcloudApiClient(HttpClient http, OvhcloudEndpoint endpoint, TimeProvider time, ILogger logger, OvhcloudLimits limits)
    {
        _sender = new OvhcloudSender(http, endpoint, logger, limits, time);
        _waiter = new OvhcloudWaiter(GetInstanceAsync, time);
        _project = endpoint.ProjectId;
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<OvhcloudInstance>> GetInstanceAsync(string id, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(OvhcloudOperations.GetInstance, OvhcloudPaths.Instance(_project, id), []);
        var read = await _sender.SendAsync<OvhcloudInstanceWire>(call, ct);
        return read.Failure is { } failure
            ? OvhcloudResult<OvhcloudInstance>.Fail(failure)
            : OvhcloudResult<OvhcloudInstance>.Accept(OvhcloudWireMapper.ToInstance(read.Value, call.Operation));
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<IReadOnlyList<OvhcloudInstance>>> ListInstancesAsync(string? region, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(OvhcloudOperations.ListInstances, OvhcloudPaths.Instances(_project), RegionQuery(region));
        var read = await _sender.SendAsync<List<OvhcloudInstanceWire>>(call, ct);
        if (read.Failure is { } failure)
        {
            return OvhcloudResult<IReadOnlyList<OvhcloudInstance>>.Fail(failure);
        }

        IReadOnlyList<OvhcloudInstance> instances = read.Value
            .Select(wire => OvhcloudWireMapper.ToInstance(Present(wire, call.Operation), call.Operation))
            .ToList();
        return OvhcloudResult<IReadOnlyList<OvhcloudInstance>>.Accept(instances);
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<IReadOnlyList<OvhcloudFlavor>>> ListFlavorsAsync(string? region, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(OvhcloudOperations.ListFlavors, OvhcloudPaths.Flavors(_project), RegionQuery(region));
        var read = await _sender.SendAsync<List<OvhcloudFlavorWire>>(call, ct);
        if (read.Failure is { } failure)
        {
            return OvhcloudResult<IReadOnlyList<OvhcloudFlavor>>.Fail(failure);
        }

        IReadOnlyList<OvhcloudFlavor> flavors = read.Value
            .Select(wire => OvhcloudWireMapper.ToFlavor(Present(wire, call.Operation), call.Operation))
            .ToList();
        return OvhcloudResult<IReadOnlyList<OvhcloudFlavor>>.Accept(flavors);
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<OvhcloudFlavor>> GetFlavorAsync(string flavorId, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(OvhcloudOperations.GetFlavor, OvhcloudPaths.Flavor(_project, flavorId), []);
        var read = await _sender.SendAsync<OvhcloudFlavorWire>(call, ct);
        return read.Failure is { } failure
            ? OvhcloudResult<OvhcloudFlavor>.Fail(failure)
            : OvhcloudResult<OvhcloudFlavor>.Accept(OvhcloudWireMapper.ToFlavor(read.Value, call.Operation));
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<IReadOnlyList<OvhcloudImage>>> ListImagesAsync(string region, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(
            OvhcloudOperations.ListImages,
            OvhcloudPaths.Images(_project),
            [
                new KeyValuePair<string, string>(OvhcloudQuery.OsType, OvhcloudQuery.Linux),
                new KeyValuePair<string, string>(OvhcloudQuery.Region, region),
            ]);
        var read = await _sender.SendAsync<List<OvhcloudImageWire>>(call, ct);
        if (read.Failure is { } failure)
        {
            return OvhcloudResult<IReadOnlyList<OvhcloudImage>>.Fail(failure);
        }

        IReadOnlyList<OvhcloudImage> images = read.Value
            .Select(wire => OvhcloudWireMapper.ToImage(Present(wire, call.Operation), call.Operation))
            .ToList();
        return OvhcloudResult<IReadOnlyList<OvhcloudImage>>.Accept(images);
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<OvhcloudImage>> GetImageAsync(string imageId, CancellationToken ct)
    {
        var call = OvhcloudCall.Get(OvhcloudOperations.GetImage, OvhcloudPaths.Image(_project, imageId), []);
        var read = await _sender.SendAsync<OvhcloudImageWire>(call, ct);
        return read.Failure is { } failure
            ? OvhcloudResult<OvhcloudImage>.Fail(failure)
            : OvhcloudResult<OvhcloudImage>.Accept(OvhcloudWireMapper.ToImage(read.Value, call.Operation));
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<OvhcloudInstance>> CreateInstanceAsync(OvhcloudNewInstance instance, CancellationToken ct)
    {
        var call = OvhcloudCall.Post(
            OvhcloudOperations.CreateInstance,
            OvhcloudPaths.Instances(_project),
            new OvhcloudCreateInstanceWire(instance.Name, instance.Region, instance.FlavorId, instance.ImageId, instance.UserData));
        var created = await _sender.SendAsync<OvhcloudInstanceWire>(call, ct);
        if (created.Failure is { } failure)
        {
            return OvhcloudResult<OvhcloudInstance>.Fail(failure);
        }

        var id = OvhcloudWireMapper.ToInstance(created.Value, call.Operation).Id;
        var running = await _waiter.WaitForAsync(
            id,
            call.Operation,
            _ => true,
            read => read.Status == OvhcloudInstanceStatus.Running && read.Ipv4Address is not null,
            OvhcloudPolling.CreateWait,
            ct);
        return OvhcloudResult<OvhcloudInstance>.Accept(running);
    }

    /// <inheritdoc/>
    public Task<OvhcloudResult> StartAsync(string id, CancellationToken ct)
    {
        return ChangeAsync(
            OvhcloudCall.Post(OvhcloudOperations.Start, OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.StartAction)),
            id,
            read => read.Status == OvhcloudInstanceStatus.Running,
            ct);
    }

    /// <inheritdoc/>
    public Task<OvhcloudResult> StopAsync(string id, CancellationToken ct)
    {
        return ChangeAsync(
            OvhcloudCall.Post(OvhcloudOperations.Stop, OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.StopAction)),
            id,
            read => read.Status == OvhcloudInstanceStatus.Stopped,
            ct);
    }

    /// <inheritdoc/>
    public Task<OvhcloudResult> RebootAsync(string id, CancellationToken ct)
    {
        return _sender.SendAsync(
            OvhcloudCall.Post(
                OvhcloudOperations.Reboot,
                OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.RebootAction),
                new OvhcloudRebootWire(OvhcloudQuery.SoftReboot)),
            ct);
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult> DeleteInstanceAsync(string id, CancellationToken ct)
    {
        var call = OvhcloudCall.Delete(OvhcloudOperations.Delete, OvhcloudPaths.Instance(_project, id));
        var deleted = await _sender.SendAsync(call, ct);
        if (deleted.Failure is not null)
        {
            return deleted;
        }

        await _waiter.WaitUntilGoneAsync(id, call.Operation, OvhcloudPolling.ChangeWait, ct);
        return deleted;
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult> ReinstallAsync(string id, string imageId, CancellationToken ct)
    {
        var call = OvhcloudCall.Post(
            OvhcloudOperations.Reinstall,
            OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.ReinstallAction),
            new OvhcloudReinstallWire(imageId));
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        // The instance runs before and after a reinstall, so it is up only once it has been seen in the middle of one.
        await _waiter.WaitForAsync(
            id,
            call.Operation,
            read => read.Status == OvhcloudInstanceStatus.Changing,
            read => read.Status == OvhcloudInstanceStatus.Running,
            OvhcloudPolling.ChangeWait,
            ct);
        return sent;
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult> ResizeAsync(string id, string flavorId, CancellationToken ct)
    {
        var call = OvhcloudCall.Post(
            OvhcloudOperations.Resize,
            OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.ResizeAction),
            new OvhcloudResizeWire(flavorId));
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        await _waiter.WaitForAsync(id, call.Operation, _ => true, read => read.FlavorId == flavorId && read.IsSettled, OvhcloudPolling.ChangeWait, ct);
        return sent;
    }

    /// <inheritdoc/>
    public async Task<OvhcloudResult<Uri>> OpenConsoleAsync(string id, CancellationToken ct)
    {
        var call = OvhcloudCall.Post(OvhcloudOperations.Console, OvhcloudPaths.InstanceAction(_project, id, OvhcloudPaths.VncAction));
        var read = await _sender.SendAsync<OvhcloudVncWire>(call, ct);
        return read.Failure is { } failure
            ? OvhcloudResult<Uri>.Fail(failure)
            : OvhcloudResult<Uri>.Accept(OvhcloudWireMapper.ToConsoleAddress(read.Value, call.Operation));
    }

    /// <summary>
    /// Builds the query that narrows a list to a region.
    /// </summary>
    /// <param name="region">The region, or <see langword="null"/> for every region.</param>
    /// <returns>The arguments; empty for every region.</returns>
    private static IReadOnlyList<KeyValuePair<string, string>> RegionQuery(string? region)
    {
        return region is null ? [] : [new KeyValuePair<string, string>(OvhcloudQuery.Region, region)];
    }

    /// <summary>
    /// Makes sure an entry of a list is present: a <c>null</c> entry makes the answer unusable.
    /// </summary>
    /// <typeparam name="TWire">The shape of the entry.</typeparam>
    /// <param name="wire">The entry.</param>
    /// <param name="operation">The label of the call, for the exception.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="OvhcloudApiException">The entry is <c>null</c>.</exception>
    private static TWire Present<TWire>(TWire? wire, string operation)
        where TWire : class
    {
        return wire ?? throw new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, operation, "the list holds an empty entry");
    }

    /// <summary>
    /// Sends a power call and waits for the instance to show the new state.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="reached">Tells whether the instance shows the new state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    /// <exception cref="OvhcloudApiException">The outcome is unknown, or the state did not show in time.</exception>
    private async Task<OvhcloudResult> ChangeAsync(
        OvhcloudCall call,
        string id,
        Func<OvhcloudInstance, bool> reached,
        CancellationToken ct)
    {
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        await _waiter.WaitForAsync(id, call.Operation, _ => true, reached, OvhcloudPolling.ChangeWait, ct);
        return sent;
    }
}
