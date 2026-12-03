using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application;

/// <summary>
/// What every operation on an existing instance shares: reading the instance the host's reference names, turning a
/// failure into an outcome, and refusing to act on an instance that is in the middle of another change.
/// </summary>
internal static class OvhcloudInstanceAccess
{
    /// <summary>
    /// Reads the instance a service refers to. An instance the platform shows as deleted counts as missing.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service; its reference is the platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance, or <c>NotFound</c> when the reference is not one the plugin issued or the project holds no such
    /// instance.
    /// </returns>
    public static async Task<OvhcloudResult<OvhcloudInstance>> LoadAsync(
        IOvhcloudApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (!OvhcloudReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return OvhcloudResult<OvhcloudInstance>.Fail(OvhcloudFailure.NotFound);
        }

        var read = await api.GetInstanceAsync(id, ct);
        if (read.Failure is null && read.Value.Status == OvhcloudInstanceStatus.Deleted)
        {
            return OvhcloudResult<OvhcloudInstance>.Fail(OvhcloudFailure.NotFound);
        }

        return read;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns no value.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing instance, otherwise a refusal.</returns>
    public static PanelActionResult ActionFor(OvhcloudFailure failure)
    {
        return failure == OvhcloudFailure.NotFound
            ? PanelActionResult.NotFound()
            : PanelActionResult.Refused(OvhcloudErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Turns the result of a call that returns no value into the answer of an operation.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="onSuccess">The answer when the call succeeded.</param>
    /// <returns><paramref name="onSuccess"/>, or the answer for the failure.</returns>
    public static PanelActionResult ActionFor(OvhcloudResult result, PanelActionResult onSuccess)
    {
        return result.Failure is { } failure ? ActionFor(failure) : onSuccess;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing instance, otherwise a refusal.</returns>
    public static ValueResult<T, PanelRefusalReason> ValueFor<T>(OvhcloudFailure failure)
        where T : class
    {
        return failure == OvhcloudFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(OvhcloudErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Makes sure an instance is in no change of state, the only condition an operation can act on.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <exception cref="OvhcloudApiException">
    /// The instance is being built, moved, reinstalled or deleted, or it is in a state the plugin does not act on (an
    /// error, a rescue, a shelve). The host retries the operation; a blocked instance needs the operator.
    /// </exception>
    public static void RequireSettled(OvhcloudInstance instance)
    {
        if (!instance.IsSettled)
        {
            throw new OvhcloudApiException(
                OvhcloudApiFailureKind.Unsettled,
                "the instance is changing state or is in a state the plugin does not act on");
        }
    }
}
