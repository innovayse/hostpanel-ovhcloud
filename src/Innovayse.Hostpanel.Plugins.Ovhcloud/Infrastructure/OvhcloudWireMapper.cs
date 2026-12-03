using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// Maps the platform's JSON shapes to the Domain types, so no Wire record leaves Infrastructure. A member the plugin needs
/// that is missing or malformed makes the answer unusable and is thrown, never guessed.
/// </summary>
internal static class OvhcloudWireMapper
{
    /// <summary>
    /// Maps an instance.
    /// </summary>
    /// <param name="wire">The instance as the API describes it.</param>
    /// <param name="operation">The label of the call that answered it, for the exception.</param>
    /// <returns>The instance.</returns>
    /// <exception cref="OvhcloudApiException">The id is not a UUID, or the name, the region or the flavor is missing.</exception>
    public static OvhcloudInstance ToInstance(OvhcloudInstanceWire wire, string operation)
    {
        if (!OvhcloudReferences.TryParse(wire.Id, out var id) || string.IsNullOrEmpty(wire.Name)
            || string.IsNullOrEmpty(wire.Region) || string.IsNullOrEmpty(wire.FlavorId))
        {
            throw Unusable(operation, "an instance in the answer lacks its id, name, region or flavor");
        }

        var addresses = (wire.IpAddresses ?? [])
            .OfType<OvhcloudIpAddressWire>()
            .Select(address => (address.Ip, address.Type, address.Version ?? 0))
            .ToList();
        return new OvhcloudInstance(
            id,
            wire.Name,
            wire.Region,
            wire.FlavorId,
            OvhcloudInstanceStatuses.Parse(wire.Status),
            OvhcloudAddresses.PickPublic(addresses, OvhcloudAddresses.Version4),
            OvhcloudAddresses.PickPublic(addresses, OvhcloudAddresses.Version6),
            wire.CurrentMonthOutgoingTraffic is >= 0 ? wire.CurrentMonthOutgoingTraffic : null);
    }

    /// <summary>
    /// Maps a flavor.
    /// </summary>
    /// <param name="wire">The flavor as the API describes it.</param>
    /// <param name="operation">The label of the call that answered it, for the exception.</param>
    /// <returns>The flavor.</returns>
    /// <exception cref="OvhcloudApiException">A member the plugin needs is missing or negative.</exception>
    public static OvhcloudFlavor ToFlavor(OvhcloudFlavorWire wire, string operation)
    {
        if (string.IsNullOrEmpty(wire.Id) || string.IsNullOrEmpty(wire.Name) || string.IsNullOrEmpty(wire.Region)
            || wire.OsType is null || wire.Vcpus is not >= 0 || wire.Ram is not >= 0 || wire.Disk is not >= 0
            || wire.Available is null || wire.Quota is null)
        {
            throw Unusable(operation, "a flavor in the answer lacks a member the plugin reads");
        }

        return new OvhcloudFlavor(
            wire.Id,
            wire.Name,
            wire.Region,
            wire.OsType,
            wire.Vcpus.GetValueOrDefault(),
            wire.Ram.GetValueOrDefault(),
            wire.Disk.GetValueOrDefault(),
            wire.Available.GetValueOrDefault(),
            wire.Quota.GetValueOrDefault());
    }

    /// <summary>
    /// Maps an image.
    /// </summary>
    /// <param name="wire">The image as the API describes it.</param>
    /// <param name="operation">The label of the call that answered it, for the exception.</param>
    /// <returns>The image.</returns>
    /// <exception cref="OvhcloudApiException">A member the plugin needs is missing.</exception>
    public static OvhcloudImage ToImage(OvhcloudImageWire wire, string operation)
    {
        if (string.IsNullOrEmpty(wire.Id) || string.IsNullOrEmpty(wire.Name) || string.IsNullOrEmpty(wire.Region)
            || wire.Status is null)
        {
            throw Unusable(operation, "an image in the answer lacks a member the plugin reads");
        }

        return new OvhcloudImage(wire.Id, wire.Name, wire.Region, wire.Status);
    }

    /// <summary>
    /// Reads the address of a console session.
    /// </summary>
    /// <param name="wire">The answer of the console call.</param>
    /// <param name="operation">The label of the call, for the exception.</param>
    /// <returns>The absolute HTTPS address.</returns>
    /// <exception cref="OvhcloudApiException">The address is missing or not an absolute HTTPS address; it is not repeated.</exception>
    public static Uri ToConsoleAddress(OvhcloudVncWire wire, string operation)
    {
        if (!Uri.TryCreate(wire.Url, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
        {
            throw Unusable(operation, "the console address is not an absolute HTTPS address");
        }

        return address;
    }

    /// <summary>
    /// Builds the exception for an answer that lacks what the plugin needs.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static OvhcloudApiException Unusable(string operation, string problem)
    {
        return new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, operation, problem);
    }
}
