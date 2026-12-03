using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Domain;

/// <summary>
/// The classification of an error answer from its status and the shape of its body.
/// </summary>
public sealed class OvhcloudErrorsTests
{
    /// <summary>
    /// Only the platform's own not found, and an authentication error in its shape, are clear refusals.
    /// </summary>
    [Fact]
    public void Classify_ClearAnswers_AreRefusals()
    {
        Assert.Equal(
            OvhcloudFailure.NotFound,
            OvhcloudErrors.Classify(HttpStatusCode.NotFound, new OvhcloudErrorShape("Client::NotFound", null)));
        Assert.Equal(
            OvhcloudFailure.AccessDenied,
            OvhcloudErrors.Classify(HttpStatusCode.Forbidden, new OvhcloudErrorShape(null, "INVALID_CREDENTIAL")));
        Assert.Equal(
            OvhcloudFailure.AccessDenied,
            OvhcloudErrors.Classify(HttpStatusCode.Unauthorized, new OvhcloudErrorShape("Client::Unauthorized", null)));
    }

    /// <summary>
    /// A 404 of another class, a body that is not the platform's, and every other status leave the outcome unknown.
    /// </summary>
    [Fact]
    public void Classify_UnclearAnswers_AreNotRefusals()
    {
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.NotFound, new OvhcloudErrorShape("Client::BadRequest", null)));
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.NotFound, null));
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.NotFound, new OvhcloudErrorShape(null, null)));
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.Forbidden, null));
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.BadRequest, new OvhcloudErrorShape("Client::BadRequest", null)));
        Assert.Null(OvhcloudErrors.Classify(HttpStatusCode.Conflict, new OvhcloudErrorShape("Client::Conflict", null)));
    }

    /// <summary>
    /// The kind of an unclear answer follows its status.
    /// </summary>
    [Fact]
    public void KindOf_Status_GivesTheKind()
    {
        Assert.Equal(OvhcloudApiFailureKind.RateLimited, OvhcloudErrors.KindOf(HttpStatusCode.TooManyRequests));
        Assert.Equal(OvhcloudApiFailureKind.ServerError, OvhcloudErrors.KindOf(HttpStatusCode.ServiceUnavailable));
        Assert.Equal(OvhcloudApiFailureKind.Unexpected, OvhcloudErrors.KindOf(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// Access denied becomes the host's AccessDenied.
    /// </summary>
    [Fact]
    public void ToRefusal_AccessDenied_IsAccessDenied()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, OvhcloudErrors.ToRefusal(OvhcloudFailure.AccessDenied));
    }
}
