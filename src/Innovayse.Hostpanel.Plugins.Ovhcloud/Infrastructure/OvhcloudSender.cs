using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides, signed the way the API requires, and reads its answer
/// within the limits of <see cref="OvhcloudLimits"/>, which <see cref="PluginHttp"/> keeps. Before the first signed call
/// it reads the API's clock once (<c>GET /auth/time</c>, which needs no credentials) and applies the difference to every
/// time stamp it signs, as the API asks, so a host whose clock drifts is not refused. A success is the JSON the caller
/// asked for. An error answer is decided from its HTTP status and the shape of its body
/// (<see cref="OvhcloudErrors.Classify"/>): a clear, final refusal comes back as a failure, everything else is thrown as an
/// <see cref="OvhcloudApiException"/> that has a kind and no inner exception. It logs the label of the call and the HTTP
/// status, and nothing else: never a key, a secret, a signature, an address or anything the platform said.
/// </summary>
internal sealed class OvhcloudSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in and sends.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the credentials the requests are signed with.
    /// </summary>
    private readonly OvhcloudEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives a credential, a signature or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly OvhcloudLimits _limits;

    /// <summary>
    /// The local clock the time stamps start from.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The seconds the API's clock is ahead of the local one, or <see langword="null"/> until it has been read.
    /// </summary>
    private long? _clockOffsetSeconds;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to sign with.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call and the time stamps are measured on.</param>
    public OvhcloudSender(HttpClient http, OvhcloudEndpoint endpoint, ILogger logger, OvhcloudLimits limits, TimeProvider time)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
        _time = time;
    }

    /// <summary>
    /// Sends a call whose answer carries nothing the caller needs.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a clear, final refusal.</returns>
    /// <exception cref="OvhcloudApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<OvhcloudResult> SendAsync(OvhcloudCall call, CancellationToken ct)
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure ? OvhcloudResult.Fail(failure) : OvhcloudResult.Accept();
    }

    /// <summary>
    /// Sends a call and reads the JSON it answers.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear, final refusal.</returns>
    /// <exception cref="OvhcloudApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<OvhcloudResult<TWire>> SendAsync<TWire>(OvhcloudCall call, CancellationToken ct)
        where TWire : class
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure
            ? OvhcloudResult<TWire>.Fail(failure)
            : OvhcloudResult<TWire>.Accept(Read<TWire>(call, exchange.Value));
    }

    /// <summary>
    /// Reads the parts of an error body the plugin compares.
    /// </summary>
    /// <param name="text">The body, which may be anything: a proxy can answer in its own words.</param>
    /// <returns>The shape, or <see langword="null"/> when the body is not a JSON object.</returns>
    private static OvhcloudErrorShape? ReadError(string text)
    {
        try
        {
            var error = JsonSerializer.Deserialize<OvhcloudErrorWire>(text, OvhcloudJson.Options);
            return error is null ? null : new OvhcloudErrorShape(error.Class, error.ErrorCode);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the JSON of a successful answer.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call it answers.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The deserialized answer.</returns>
    /// <exception cref="OvhcloudApiException">The body is not the expected JSON.</exception>
    private static TWire Read<TWire>(OvhcloudCall call, OvhcloudReply reply)
        where TWire : class
    {
        try
        {
            return JsonSerializer.Deserialize<TWire>(reply.Text, OvhcloudJson.Options)
                ?? throw new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, call.Operation, reply.Status, "the answer is empty");
        }
        catch (JsonException)
        {
            throw new OvhcloudApiException(
                OvhcloudApiFailureKind.Unexpected,
                call.Operation,
                reply.Status,
                "the answer is not the expected JSON");
        }
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    /// <exception cref="InvalidOperationException">The fault is a value this code does not handle.</exception>
    private static OvhcloudApiException Translate(OvhcloudCall call, HttpStatusCode? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Refuse(call, status, "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Refuse(call, status, "the answer did not come from the platform's address");
            case PluginHttpFault.TimedOut:
                return new OvhcloudApiException(
                    OvhcloudApiFailureKind.TimedOut,
                    call.Operation,
                    "the platform did not answer within the deadline");
            case PluginHttpFault.Transport:
                return new OvhcloudApiException(
                    OvhcloudApiFailureKind.Unreachable,
                    call.Operation,
                    "the platform could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>
    /// Builds the exception for a fault that concerns an answer, naming its HTTP status when there is one.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static OvhcloudApiException Refuse(OvhcloudCall call, HttpStatusCode? status, string problem)
    {
        return status is { } code
            ? new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, call.Operation, code, problem)
            : new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, call.Operation, problem);
    }

    /// <summary>
    /// Reads the API's clock once and keeps the difference to the local one.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The seconds the API's clock is ahead of the local one; negative when it is behind.</returns>
    /// <exception cref="OvhcloudApiException">The clock could not be read.</exception>
    private async Task<long> ClockOffsetAsync(CancellationToken ct)
    {
        if (_clockOffsetSeconds is { } known)
        {
            return known;
        }

        var call = new OvhcloudCall(HttpMethod.Get, OvhcloudOperations.ReadTime, OvhcloudPaths.Time, [], null, Signed: false);
        var exchange = await ExchangeAsync(call, ct);
        if (exchange.Failure is not null
            || !long.TryParse(exchange.Value.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var serverTime))
        {
            throw new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, call.Operation, "the clock of the platform could not be read");
        }

        var offset = serverTime - _time.GetUtcNow().ToUnixTimeSeconds();
        _clockOffsetSeconds = offset;
        return offset;
    }

    /// <summary>
    /// Makes sure an answer is not a redirect and came from the API's own address.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="OvhcloudApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequireApiAnswer(OvhcloudCall call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw new OvhcloudApiException(
                OvhcloudApiFailureKind.Unexpected,
                call.Operation,
                response.StatusCode,
                "the platform answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>
    /// Sends a call and reads the whole answer within the limits.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of a success, or a clear, final refusal.</returns>
    /// <exception cref="OvhcloudApiException">
    /// The answer is not a clear refusal, comes from another address, is too large, is not complete within the deadline,
    /// or the platform could not be reached.
    /// </exception>
    private async Task<OvhcloudResult<OvhcloudReply>> ExchangeAsync(OvhcloudCall call, CancellationToken ct)
    {
        var offset = call.Signed ? await ClockOffsetAsync(ct) : 0;
        using var message = BuildMessage(call, offset);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            try
            {
                RequireApiAnswer(call, response);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                return Classify(call, response, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }
        }
    }

    /// <summary>
    /// Classifies an answer that came from the API: a success, a clear and final refusal, or an outcome that is unknown.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="text">The body.</param>
    /// <returns>The answer of a success, or a clear, final refusal.</returns>
    /// <exception cref="OvhcloudApiException">The answer is not a clear refusal.</exception>
    private OvhcloudResult<OvhcloudReply> Classify(OvhcloudCall call, HttpResponseMessage response, string text)
    {
        if (response.IsSuccessStatusCode)
        {
            return OvhcloudResult<OvhcloudReply>.Accept(new OvhcloudReply(response.StatusCode, text));
        }

        if (OvhcloudErrors.Classify(response.StatusCode, ReadError(text)) is { } failure)
        {
            _logger.LogWarning("OVHcloud {Operation} was refused (HTTP {Status}).", call.Operation, (int)response.StatusCode);
            return OvhcloudResult<OvhcloudReply>.Fail(failure);
        }

        throw new OvhcloudApiException(
            OvhcloudErrors.KindOf(response.StatusCode),
            call.Operation,
            response.StatusCode,
            "unexpected answer");
    }

    /// <summary>
    /// Builds the request of a call; a signed call carries the application key, the consumer key, the time stamp and the
    /// signature over the address and the body exactly as they are sent.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="clockOffsetSeconds">The seconds the API's clock is ahead of the local one.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(OvhcloudCall call, long clockOffsetSeconds)
    {
        var address = _endpoint.Resolve(call.Path, call.Query);
        var message = new HttpRequestMessage(call.Method, address);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        var body = call.Body ?? string.Empty;
        if (call.Body is not null)
        {
            message.Content = new StringContent(call.Body, Encoding.UTF8, JsonMediaType);
        }

        if (call.Signed)
        {
            var timestamp = _time.GetUtcNow().ToUnixTimeSeconds() + clockOffsetSeconds;
            message.Headers.Add(OvhcloudHeaders.Application, _endpoint.ApplicationKey);
            message.Headers.Add(OvhcloudHeaders.Consumer, _endpoint.ConsumerKey);
            message.Headers.Add(OvhcloudHeaders.Timestamp, timestamp.ToString(CultureInfo.InvariantCulture));
            message.Headers.Add(
                OvhcloudHeaders.Signature,
                OvhcloudSigner.Sign(
                    _endpoint.ApplicationSecret,
                    _endpoint.ConsumerKey,
                    call.Method,
                    address.AbsoluteUri,
                    body,
                    timestamp));
        }

        return message;
    }
}
