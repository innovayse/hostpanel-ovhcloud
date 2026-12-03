using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake OVHcloud behind a
/// fake transport, a recording logger and a clock whose pauses take no time. It is the one place a provider is built in
/// the tests, and it also builds the contexts the tests send. The host name is the real one of the Europe API, as the
/// plugin sends nothing anywhere else; the fake platform answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The root password every sample create asks for; synthetic. The platform cannot apply it.
    /// </summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>
    /// The SSH public key every sample create sends; synthetic.
    /// </summary>
    public const string SampleKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGZha2Uta2V5LWZvci10ZXN0cy1vbmx5LTAwMDAwMDA= client@example.test";

    /// <summary>
    /// The host name of the saved server: the Europe API, which the fake platform answers.
    /// </summary>
    public const string Host = "eu.api.ovh.com";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with the sample project and the region set.
    /// </summary>
    public ProviderHarness()
        : this(FakeOvhcloud.Region)
    {
    }

    /// <summary>
    /// Initializes the harness with the sample project.
    /// </summary>
    /// <param name="region">The value of the region setting, or <see langword="null"/> to leave the setting out.</param>
    public ProviderHarness(string? region)
    {
        Clock = new SteppingClock(Now);
        Cloud = new FakeOvhcloud(Clock);
        Transport = new FakePanelTransport(Cloud);
        Log = new RecordingLogger<OvhcloudProvisioningProvider>();
        Store = new InMemoryPluginStore();
        var settings = new Dictionary<string, string?>();
        if (region is not null)
        {
            settings["integration:ovhcloud:region"] = region;
        }

        Provider = new OvhcloudProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>
    /// Gets the fake OVHcloud.
    /// </summary>
    public FakeOvhcloud Cloud { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<OvhcloudProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its marks in.
    /// </summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>
    /// Gets the clock, which counts the pauses and shows how long the plugin waited.
    /// </summary>
    public SteppingClock Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public OvhcloudProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the fake: the Europe API over HTTPS on the default port, with the sample credentials.
    /// </summary>
    /// <param name="consumerKey">The consumer key to save; the fake accepts <see cref="FakeOvhcloud.ConsumerKey"/>.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <param name="host">The host name to save.</param>
    /// <param name="projectId">The project id to save.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        string? consumerKey = FakeOvhcloud.ConsumerKey,
        bool useSsl = true,
        string host = Host,
        string? projectId = FakeOvhcloud.ProjectId)
    {
        return new PanelServerConnection(
            7,
            "cloud-one",
            host,
            null,
            null,
            useSsl,
            FakeOvhcloud.ApplicationKey,
            FakeOvhcloud.ApplicationSecret,
            consumerKey,
            projectId);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The instance's reference, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Builds the context of an operation on one instance.
    /// </summary>
    /// <param name="instance">The instance the context is for.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(FakeInstance instance)
    {
        return new PanelAccountContext(Server(), Service(instance.Id));
    }

    /// <summary>
    /// Builds the context of an operation on a reference the platform does not hold.
    /// </summary>
    /// <returns>The context.</returns>
    public static PanelAccountContext OnUnknown()
    {
        return new PanelAccountContext(Server(), Service("00000000-0000-4000-8000-000000000000"));
    }

    /// <summary>
    /// Tells whether the provider has a mark set on an instance, by reading the store the way the provider does.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="mark">The mark.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    public async Task<bool> IsMarkedAsync(FakeInstance instance, OvhcloudMark mark)
    {
        return await Store.GetAsync(OvhcloudMarkKeys.For(instance.Id, mark), CancellationToken.None) is not null;
    }

    /// <summary>
    /// Sets a mark on an instance, as if the provider had set it earlier.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>A task that completes when the mark is in the store.</returns>
    public Task MarkAsync(FakeInstance instance, OvhcloudMark mark)
    {
        return Store.SetAsync(OvhcloudMarkKeys.For(instance.Id, mark), OvhcloudMarkKeys.SetValue, CancellationToken.None);
    }

    /// <summary>
    /// Builds a create for the sample client.
    /// </summary>
    /// <param name="name">The instance name the host chose.</param>
    /// <param name="plan">The plan name.</param>
    /// <param name="image">The image id.</param>
    /// <param name="sshKey">The SSH public key, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public static VirtualServerCreateContext Create(
        string name = "web-0142",
        string plan = "b3-8",
        string image = FakeOvhcloud.UbuntuImageId,
        string? sshKey = SampleKey)
    {
        return new VirtualServerCreateContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            new PanelPackage(plan),
            image,
            name,
            SamplePassword,
            sshKey);
    }
}
