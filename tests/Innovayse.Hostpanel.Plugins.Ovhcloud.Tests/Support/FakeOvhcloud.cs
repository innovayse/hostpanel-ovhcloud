using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// A fake OVHcloud API for one Public Cloud project, written from the documented API schema (<c>/1.0/cloud.json</c> and
/// <c>/1.0/auth.json</c>): the shapes of its answers are the documented models (<c>cloud.instance.Instance</c>,
/// <c>cloud.flavor.Flavor</c>, <c>cloud.image.Image</c>, <c>cloud.instance.InstanceVnc</c>), its error bodies carry a
/// <c>class</c> and a <c>message</c>, and every call but <c>GET /auth/time</c> must carry the application key, the consumer
/// key, a time stamp and a signature that the fake checks itself. It keeps the state of a few instances, lets a change take
/// a few reads to settle, and records every request.
/// </summary>
internal sealed class FakeOvhcloud : HttpMessageHandler
{
    /// <summary>
    /// The application key the fake accepts; synthetic.
    /// </summary>
    public const string ApplicationKey = "sampleAppKey0123";

    /// <summary>
    /// The application secret the fake checks signatures with; synthetic.
    /// </summary>
    public const string ApplicationSecret = "sampleAppSecret0123456789abcdef";

    /// <summary>
    /// The consumer key the fake accepts; synthetic.
    /// </summary>
    public const string ConsumerKey = "sampleConsumerKey0123456789abcdef";

    /// <summary>
    /// The Public Cloud project id.
    /// </summary>
    public const string ProjectId = "0123456789abcdef0123456789abcdef";

    /// <summary>
    /// The region of the settings.
    /// </summary>
    public const string Region = "GRA11";

    /// <summary>
    /// The id of the small Linux flavor.
    /// </summary>
    public const string SmallFlavorId = "2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e01";

    /// <summary>
    /// The id of the large Linux flavor.
    /// </summary>
    public const string LargeFlavorId = "2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e02";

    /// <summary>
    /// The id of the Ubuntu image.
    /// </summary>
    public const string UbuntuImageId = "5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b01";

    /// <summary>
    /// The id of the Debian image.
    /// </summary>
    public const string DebianImageId = "5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b02";

    /// <summary>
    /// The seconds the fake's clock is ahead of the plugin's.
    /// </summary>
    public const long ClockAheadSeconds = 37;

    /// <summary>
    /// The path every project call starts with.
    /// </summary>
    public const string ProjectPrefix = "/1.0/cloud/project/" + ProjectId;

    /// <summary>
    /// The clock the fake's own time is read from.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The counter the next instance id and address are built from.
    /// </summary>
    private int _next = 1;

    /// <summary>
    /// Initializes the fake with the documented sample catalogue.
    /// </summary>
    /// <param name="time">The clock the fake's time is read from; it runs <see cref="ClockAheadSeconds"/> ahead.</param>
    public FakeOvhcloud(TimeProvider time)
    {
        _time = time;
        Flavors.Add(new FakeFlavor(SmallFlavorId, "b3-8", Region, "linux", 2, 8, 50, true, 10));
        Flavors.Add(new FakeFlavor(LargeFlavorId, "b3-16", Region, "linux", 4, 16, 100, true, 10));
        Flavors.Add(new FakeFlavor("2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e03", "win-b3-8", Region, "windows", 2, 8, 50, true, 10));
        Flavors.Add(new FakeFlavor("2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e04", "c3-4", Region, "linux", 2, 4, 50, false, 10));
        Flavors.Add(new FakeFlavor("2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e05", "r3-64", Region, "linux", 8, 64, 200, true, 0));
        Flavors.Add(new FakeFlavor("2f6c0c6e-1b7a-4f3c-9d55-0a1b2c3d4e06", "b3-8", "BHS5", "linux", 2, 8, 50, true, 10));
        Images.Add(new FakeImage(UbuntuImageId, "Ubuntu 24.04", Region, "active"));
        Images.Add(new FakeImage(DebianImageId, "Debian 12", Region, "active"));
        Images.Add(new FakeImage("5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b03", "Old Linux", Region, "deleted"));
        Images.Add(new FakeImage("5c8a6a3e-7d1f-4c2b-8e9a-1f2e3d4c5b04", "Ubuntu 24.04", "BHS5", "active"));
    }

    /// <summary>
    /// Gets the instances, by id.
    /// </summary>
    public Dictionary<string, FakeInstance> Instances { get; } = [];

    /// <summary>
    /// Gets the flavors of every region.
    /// </summary>
    public List<FakeFlavor> Flavors { get; } = [];

    /// <summary>
    /// Gets the images of every region.
    /// </summary>
    public List<FakeImage> Images { get; } = [];

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets or sets how many reads a change shows before it settles.
    /// </summary>
    public int ChangeReads { get; set; } = 1;

    /// <summary>
    /// Gets or sets an answer that replaces the normal one, or <see langword="null"/>; a test can throw from it.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>
    /// Builds an error answer in the documented shape: a <c>class</c> and a <c>message</c>.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="errorClass">The error class, for example <c>Client::NotFound</c>.</param>
    /// <param name="message">The message; a test puts caller text in it to prove the plugin never reads it.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Error(HttpStatusCode status, string errorClass, string message = "synthetic message")
    {
        return Json(status, new Dictionary<string, object?> { ["class"] = errorClass, ["message"] = message });
    }

    /// <summary>
    /// Builds an authentication error answer in the documented shape: an <c>errorCode</c>, an <c>httpCode</c> and a
    /// <c>message</c>.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="errorCode">The error code, for example <c>INVALID_CREDENTIAL</c>.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage AuthError(HttpStatusCode status, string errorCode)
    {
        return Json(
            status,
            new Dictionary<string, object?>
            {
                ["errorCode"] = errorCode,
                ["httpCode"] = ((int)status).ToString(CultureInfo.InvariantCulture),
                ["message"] = "synthetic message",
            });
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object? value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Computes a signature the way the API documents it, independently of the plugin's own code.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="address">The address as sent.</param>
    /// <param name="body">The body as sent.</param>
    /// <param name="timestamp">The time stamp as sent.</param>
    /// <returns>The signature.</returns>
    public static string Signature(string method, string address, string body, string timestamp)
    {
        var text = ApplicationSecret + "+" + ConsumerKey + "+" + method + "+" + address + "+" + body + "+" + timestamp;
        return "$1$" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>
    /// Adds an instance.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="status">The status word.</param>
    /// <param name="flavorId">The id of the flavor.</param>
    /// <returns>The instance.</returns>
    public FakeInstance AddInstance(string name, string status = "ACTIVE", string flavorId = SmallFlavorId)
    {
        var number = _next++;
        var instance = new FakeInstance
        {
            Id = "9b1d3f2a-0c4e-4d6f-8a1b-" + number.ToString("D12", CultureInfo.InvariantCulture),
            Name = name,
            FlavorId = flavorId,
            ImageId = UbuntuImageId,
            Status = status,
            PublicIp = "192.0.2." + (number % 250 + 1).ToString(CultureInfo.InvariantCulture),
            PublicIpv6 = "2001:db8::" + (number % 250 + 1).ToString("x", CultureInfo.InvariantCulture),
            OutgoingTraffic = 1_234_567,
        };
        Instances[instance.Id] = instance;
        return instance;
    }

    /// <summary>
    /// Counts the requests with a method and a path below the project.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path below the project, starting with a slash, for example <c>/instance</c>.</param>
    /// <returns>How many were sent.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == ProjectPrefix + path);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value));
        var recorded = new RecordedRequest(request.Method, uri, uri.AbsolutePath, ParseQuery(uri.Query), body, headers);
        Requests.Add(recorded);
        var answer = Override?.Invoke(recorded) ?? Respond(recorded);

        // The real handler sets it to the request the answer finally came from; a test that simulates a redirect sets its own.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Reads a query string.
    /// </summary>
    /// <param name="query">The query, with its leading question mark.</param>
    /// <returns>The arguments, decoded.</returns>
    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(parts => Uri.UnescapeDataString(parts[0]), parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
    }

    /// <summary>
    /// Describes an instance as the documented model does.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The body.</returns>
    private static Dictionary<string, object?> Describe(FakeInstance instance)
    {
        var addresses = new List<Dictionary<string, object?>>
        {
            new() { ["ip"] = "10.0.0.5", ["type"] = "private", ["version"] = 4, ["networkId"] = "net-private", ["gatewayIp"] = null },
        };
        if (instance.PublicIp is not null)
        {
            addresses.Add(new() { ["ip"] = instance.PublicIp, ["type"] = "public", ["version"] = 4, ["networkId"] = "net-public", ["gatewayIp"] = "192.0.2.254" });
        }

        if (instance.PublicIpv6 is not null)
        {
            addresses.Add(new() { ["ip"] = instance.PublicIpv6, ["type"] = "public", ["version"] = 6, ["networkId"] = "net-public", ["gatewayIp"] = null });
        }

        return new Dictionary<string, object?>
        {
            ["id"] = instance.Id,
            ["name"] = instance.Name,
            ["status"] = instance.Status,
            ["region"] = instance.Region,
            ["flavorId"] = instance.FlavorId,
            ["imageId"] = instance.ImageId,
            ["created"] = "2026-11-11T09:30:00Z",
            ["ipAddresses"] = addresses,
            ["monthlyBilling"] = null,
            ["operationIds"] = Array.Empty<string>(),
            ["planCode"] = "b3-8.consumption",
            ["sshKeyId"] = null,
            ["currentMonthOutgoingTraffic"] = instance.OutgoingTraffic,
        };
    }

    /// <summary>
    /// Describes a flavor as the documented model does.
    /// </summary>
    /// <param name="flavor">The flavor.</param>
    /// <returns>The body.</returns>
    private static Dictionary<string, object?> Describe(FakeFlavor flavor)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = flavor.Id,
            ["name"] = flavor.Name,
            ["region"] = flavor.Region,
            ["osType"] = flavor.OsType,
            ["vcpus"] = flavor.Vcpus,
            ["ram"] = flavor.Ram,
            ["disk"] = flavor.Disk,
            ["available"] = flavor.Available,
            ["quota"] = flavor.Quota,
            ["type"] = "ovh.ssd.cpu",
            ["inboundBandwidth"] = 500,
            ["outboundBandwidth"] = 500,
            ["planCodes"] = new Dictionary<string, object?> { ["hourly"] = flavor.Name + ".consumption", ["monthly"] = null },
            ["capabilities"] = Array.Empty<object>(),
        };
    }

    /// <summary>
    /// Describes an image as the documented model does.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The body.</returns>
    private static Dictionary<string, object?> Describe(FakeImage image)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = image.Id,
            ["name"] = image.Name,
            ["region"] = image.Region,
            ["status"] = image.Status,
            ["type"] = "linux",
            ["visibility"] = "public",
            ["user"] = "ubuntu",
            ["minDisk"] = 0,
            ["minRam"] = 0,
            ["size"] = 2.5,
            ["creationDate"] = "2026-10-01T00:00:00Z",
            ["flavorType"] = null,
            ["planCode"] = null,
            ["tags"] = null,
        };
    }

    /// <summary>
    /// Builds the documented answer for a resource the project does not hold.
    /// </summary>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage NotFound()
    {
        return Error(HttpStatusCode.NotFound, "Client::NotFound", "The requested object does not exist");
    }

    /// <summary>
    /// Answers a request the way the API would.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Respond(RecordedRequest request)
    {
        var now = _time.GetUtcNow().ToUnixTimeSeconds() + ClockAheadSeconds;
        if (request.Method == HttpMethod.Get && request.Path == "/1.0/auth/time")
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(now.ToString(CultureInfo.InvariantCulture)) };
        }

        if (request.Header("X-Ovh-Application") != ApplicationKey || request.Header("X-Ovh-Consumer") != ConsumerKey)
        {
            return AuthError(HttpStatusCode.Forbidden, "INVALID_CREDENTIAL");
        }

        var timestamp = request.Header("X-Ovh-Timestamp");
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var sent) || Math.Abs(sent - now) > 2)
        {
            return Error(HttpStatusCode.BadRequest, "Client::BadRequest", "Query out of time");
        }

        if (request.Header("X-Ovh-Signature") != Signature(request.Method.Method, request.Address.AbsoluteUri, request.Body, timestamp))
        {
            return Error(HttpStatusCode.BadRequest, "Client::BadRequest", "Invalid signature");
        }

        if (!request.Path.StartsWith(ProjectPrefix + "/", StringComparison.Ordinal))
        {
            return NotFound();
        }

        return Route(request, request.Path[(ProjectPrefix.Length + 1)..].Split('/'));
    }

    /// <summary>
    /// Routes a signed request below the project.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="segments">The path segments below the project.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request, string[] segments)
    {
        var region = request.Query.GetValueOrDefault("region");
        switch (segments)
        {
            case ["instance"] when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, Instances.Values.Where(i => region is null || i.Region == region).Select(Describe).ToList());
            case ["instance"] when request.Method == HttpMethod.Post:
                return Create(request);
            case ["instance", var id] when request.Method == HttpMethod.Get:
                return Read(id);
            case ["instance", var id] when request.Method == HttpMethod.Delete:
                return Delete(id);
            case ["instance", var id, var action] when request.Method == HttpMethod.Post:
                return Act(id, action, request);
            case ["flavor"] when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, Flavors.Where(f => region is null || f.Region == region).Select(Describe).ToList());
            case ["flavor", var id] when request.Method == HttpMethod.Get:
                return Flavors.FirstOrDefault(f => f.Id == id) is { } flavor ? Json(HttpStatusCode.OK, Describe(flavor)) : NotFound();
            case ["image"] when request.Method == HttpMethod.Get:
                // Every sample image is a Linux one, so an osType of linux keeps them all and any other keeps none.
                var linux = request.Query.GetValueOrDefault("osType") is null or "linux";
                return Json(
                    HttpStatusCode.OK,
                    Images.Where(i => linux && (region is null || i.Region == region)).Select(Describe).ToList());
            case ["image", var id] when request.Method == HttpMethod.Get:
                return Images.FirstOrDefault(i => i.Id == id) is { } image ? Json(HttpStatusCode.OK, Describe(image)) : NotFound();
            default:
                return NotFound();
        }
    }

    /// <summary>
    /// Creates an instance from the documented body; it is built for <see cref="ChangeReads"/> reads.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The new instance in <c>BUILD</c>.</returns>
    private HttpResponseMessage Create(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var flavorId = root.GetProperty("flavorId").GetString() ?? string.Empty;
        var instance = AddInstance(root.GetProperty("name").GetString() ?? string.Empty, "BUILD", flavorId);
        instance.Region = root.GetProperty("region").GetString() ?? string.Empty;
        instance.ImageId = root.GetProperty("imageId").GetString() ?? string.Empty;
        instance.UserData = root.GetProperty("userData").GetString() ?? string.Empty;
        var ip = instance.PublicIp;
        instance.PublicIp = null;
        instance.Begin("BUILD", "ACTIVE", ChangeReads);
        var answer = Json(HttpStatusCode.OK, Describe(instance));
        instance.PublicIp = ip;
        return answer;
    }

    /// <summary>
    /// Reads an instance, moving a change one read on.
    /// </summary>
    /// <param name="id">The id in the path.</param>
    /// <returns>The instance, or the documented not found answer.</returns>
    private HttpResponseMessage Read(string id)
    {
        if (!Instances.TryGetValue(id, out var instance))
        {
            return NotFound();
        }

        var answer = Json(HttpStatusCode.OK, Describe(instance));
        if (instance.Settles is { } settles)
        {
            if (instance.ReadsLeft > 0)
            {
                instance.ReadsLeft--;
            }
            else if (instance.Vanishes)
            {
                Instances.Remove(id);
            }
            else
            {
                instance.Status = settles;
                instance.Settles = null;
            }
        }

        return answer;
    }

    /// <summary>
    /// Deletes an instance; it shows <c>DELETING</c> for <see cref="ChangeReads"/> reads and then is gone.
    /// </summary>
    /// <param name="id">The id in the path.</param>
    /// <returns>An empty success, or the documented not found answer.</returns>
    private HttpResponseMessage Delete(string id)
    {
        if (!Instances.TryGetValue(id, out var instance))
        {
            return NotFound();
        }

        instance.Begin("DELETING", "DELETED", ChangeReads);
        instance.Vanishes = true;
        return Json(HttpStatusCode.OK, null);
    }

    /// <summary>
    /// Runs an action of an instance.
    /// </summary>
    /// <param name="id">The id in the path.</param>
    /// <param name="action">The action.</param>
    /// <param name="request">The request, for its body.</param>
    /// <returns>The documented answer of the action.</returns>
    private HttpResponseMessage Act(string id, string action, RecordedRequest request)
    {
        if (!Instances.TryGetValue(id, out var instance))
        {
            return NotFound();
        }

        switch (action)
        {
            case "start":
                instance.Begin("SHUTOFF", "ACTIVE", ChangeReads);
                return Json(HttpStatusCode.OK, null);
            case "stop":
                instance.Begin("ACTIVE", "SHUTOFF", ChangeReads);
                return Json(HttpStatusCode.OK, null);
            case "reboot":
                return Json(HttpStatusCode.OK, null);
            case "reinstall":
                using (var body = JsonDocument.Parse(request.Body))
                {
                    instance.ImageId = body.RootElement.GetProperty("imageId").GetString() ?? string.Empty;
                }

                instance.Begin("REBUILD", "ACTIVE", ChangeReads);
                return Json(HttpStatusCode.OK, Describe(instance));
            case "resize":
                using (var body = JsonDocument.Parse(request.Body))
                {
                    instance.FlavorId = body.RootElement.GetProperty("flavorId").GetString() ?? string.Empty;
                }

                instance.Begin("RESIZE", "ACTIVE", ChangeReads);
                return Json(HttpStatusCode.OK, Describe(instance));
            case "vnc":
                return Json(
                    HttpStatusCode.OK,
                    new Dictionary<string, object?> { ["type"] = "novnc", ["url"] = "https://compute.gra11.example.test/vnc_auto.html?token=secret-console-token" });
            default:
                return NotFound();
        }
    }
}
