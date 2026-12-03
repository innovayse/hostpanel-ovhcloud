using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Infrastructure;

/// <summary>
/// What goes on the wire: the signed headers, the clock read once, and what a failure reveals.
/// </summary>
public sealed class OvhcloudApiClientTests
{
    /// <summary>
    /// The harness under test.
    /// </summary>
    private readonly ProviderHarness _harness = new();

    /// <summary>
    /// Every call but the clock carries the application key, the consumer key, the time stamp on the API's clock and a
    /// signature the fake recomputes; the secret itself never travels.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Calls_AreSignedWithTheApiClockAndNeverCarryTheSecret()
    {
        await _harness.Provider.ListPlansAsync(new VirtualServerCatalogContext(ProviderHarness.Server()), CancellationToken.None);

        var signed = Assert.Single(_harness.Cloud.Requests, request => request.Path.EndsWith("/flavor", StringComparison.Ordinal));
        var expectedTime = ProviderHarness.Now.ToUnixTimeSeconds() + FakeOvhcloud.ClockAheadSeconds;
        Assert.Equal(FakeOvhcloud.ApplicationKey, signed.Header("X-Ovh-Application"));
        Assert.Equal(FakeOvhcloud.ConsumerKey, signed.Header("X-Ovh-Consumer"));
        Assert.Equal(expectedTime.ToString(CultureInfo.InvariantCulture), signed.Header("X-Ovh-Timestamp"));
        Assert.Equal(
            FakeOvhcloud.Signature("GET", signed.Address.AbsoluteUri, string.Empty, signed.Header("X-Ovh-Timestamp")),
            signed.Header("X-Ovh-Signature"));
        Assert.All(
            _harness.Cloud.Requests,
            request => Assert.DoesNotContain(
                request.Headers.Values,
                value => value.Contains(FakeOvhcloud.ApplicationSecret, StringComparison.Ordinal)));
        Assert.Equal("https", signed.Address.Scheme);
        Assert.Equal(443, signed.Address.Port);
    }

    /// <summary>
    /// The API's clock is read once per operation, without credentials, however many calls follow.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Clock_IsReadOncePerOperationWithoutCredentials()
    {
        await _harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var reads = _harness.Cloud.Requests.Where(request => request.Path == "/1.0/auth/time").ToList();
        var read = Assert.Single(reads);
        Assert.Equal(string.Empty, read.Header("X-Ovh-Consumer"));
        Assert.Equal(string.Empty, read.Header("X-Ovh-Signature"));
        Assert.True(_harness.Cloud.Requests.Count > 3);
    }

    /// <summary>
    /// Refused credentials (the documented 403 with an error code) are a refusal with AccessDenied, never thrown.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InvalidCredential_IsAccessDenied()
    {
        var context = new VirtualServerCatalogContext(ProviderHarness.Server(consumerKey: "wrongConsumerKey"));

        var result = await _harness.Provider.ListPlansAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A server error, a body that is not the platform's and a redirect are thrown with a kind, and the message holds no
    /// platform text, no address and no credential.
    /// </summary>
    /// <param name="status">The HTTP status the fake answers.</param>
    /// <param name="kind">The kind expected.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, OvhcloudApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, OvhcloudApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.Conflict, OvhcloudApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Found, OvhcloudApiFailureKind.Unexpected)]
    public async Task UnclearAnswers_AreThrownWithoutLeaking(HttpStatusCode status, OvhcloudApiFailureKind kind)
    {
        var instance = _harness.Cloud.AddInstance("web-1");
        _harness.Cloud.Override = request =>
            request.Method == HttpMethod.Get && request.Path.Contains("/instance/", StringComparison.Ordinal)
                ? FakeOvhcloud.Error(status, "Server::InternalServerError", "detail for owner@example.test")
                : null;

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.Equal(kind, thrown.Kind);
        Assert.DoesNotContain("owner@example.test", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("eu.api.ovh.com", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeOvhcloud.ConsumerKey, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(
            _harness.Log.Lines,
            line => line.Contains("owner@example.test", StringComparison.Ordinal)
                || line.Contains(FakeOvhcloud.ConsumerKey, StringComparison.Ordinal));
    }

    /// <summary>
    /// An answer that finally came from another host is thrown, so a redirect cannot steer the plugin to a stranger.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AnswerFromAnotherHost_IsThrown()
    {
        _harness.Cloud.Override = request =>
        {
            var answer = FakeOvhcloud.Json(HttpStatusCode.OK, Array.Empty<object>());
            answer.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://stranger.example.test/1.0/auth/time");
            return answer;
        };

        var thrown = await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.ListPlansAsync(new VirtualServerCatalogContext(ProviderHarness.Server()), CancellationToken.None));

        Assert.Equal(OvhcloudApiFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain("stranger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A clock answer that is not a number is thrown, and nothing signed is sent with a guessed time.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnreadableClock_IsThrownBeforeAnySignedCall()
    {
        _harness.Cloud.Override = request => request.Path == "/1.0/auth/time"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("soon") }
            : null;

        await Assert.ThrowsAsync<OvhcloudApiException>(
            () => _harness.Provider.ListPlansAsync(new VirtualServerCatalogContext(ProviderHarness.Server()), CancellationToken.None));

        Assert.Single(_harness.Cloud.Requests);
    }
}
