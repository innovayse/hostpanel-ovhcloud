using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// Decides what an error answer of the platform means, from its HTTP status and the shape of its body only. A clear,
/// final refusal becomes an <see cref="OvhcloudFailure"/>; everything else leaves the outcome unknown and is thrown by the
/// caller with the kind <see cref="KindOf"/> gives.
/// </summary>
public static class OvhcloudErrors
{
    /// <summary>
    /// The error class the platform answers for a resource it does not hold.
    /// </summary>
    public const string NotFoundClass = "Client::NotFound";

    /// <summary>
    /// Classifies an error answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="shape">The parts of the body the plugin compares, or <see langword="null"/> when the body is not the platform's error JSON.</param>
    /// <returns>
    /// <see cref="OvhcloudFailure.NotFound"/> for a 404 whose class is <see cref="NotFoundClass"/>,
    /// <see cref="OvhcloudFailure.AccessDenied"/> for a 401 or 403 in the platform's shape, otherwise
    /// <see langword="null"/>: the outcome is unknown.
    /// </returns>
    public static OvhcloudFailure? Classify(HttpStatusCode status, OvhcloudErrorShape? shape)
    {
        if (shape is null || !shape.IsPlatformError)
        {
            return null;
        }

        return status switch
        {
            HttpStatusCode.NotFound when shape.Class == NotFoundClass => OvhcloudFailure.NotFound,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => OvhcloudFailure.AccessDenied,
            _ => null,
        };
    }

    /// <summary>
    /// Gives the kind of an error answer that is not a clear refusal.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The kind.</returns>
    public static OvhcloudApiFailureKind KindOf(HttpStatusCode status)
    {
        if (status == HttpStatusCode.TooManyRequests)
        {
            return OvhcloudApiFailureKind.RateLimited;
        }

        return (int)status >= 500 ? OvhcloudApiFailureKind.ServerError : OvhcloudApiFailureKind.Unexpected;
    }

    /// <summary>
    /// Turns a refusal that is not a missing resource into the host's reason.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The reason.</returns>
    /// <exception cref="InvalidOperationException">The failure is a value this code does not handle.</exception>
    public static PanelRefusalReason ToRefusal(OvhcloudFailure failure)
    {
        return failure switch
        {
            OvhcloudFailure.AccessDenied => PanelRefusalReason.AccessDenied,
            OvhcloudFailure.NotFound => PanelRefusalReason.Other,
            _ => throw new InvalidOperationException("The failure is a value this code does not handle."),
        };
    }
}
