using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application;

/// <summary>
/// OVHcloud Public Cloud as a Hostpanel virtual server plugin (<see cref="IVirtualServerPlugin"/>, with the server listing
/// of <see cref="IVirtualServerListPlugin"/>). One instance serves every OVHcloud project: each call carries its server
/// record, which names the API region by its host name and holds the application key, the application secret, the
/// consumer key and the Public Cloud project id, and the plugin keeps no state between calls. The provisioning reference
/// of a virtual server is its instance id. A create is keyed on the instance name the host chose and stored before the
/// first call, so a repeated create finds the instance and answers <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// What the plugin remembers besides that (that the host suspended an instance) is kept in the host's plugin store.
/// </summary>
/// <remarks>
/// OVHcloud bills an instance until it is deleted, powered off or not, so a terminate deletes it for good. Every change
/// waits for the instance to show it, for ninety seconds on the clock (five minutes for a create), and throws when it has
/// not, so the host retries and a create that has not finished leaves the service pending. An answer that is not a clear,
/// final refusal is thrown too. The platform's own sentences are never returned or logged. A Linux image of the platform
/// has no root password and the API cannot set or reset one, so the create needs the client's SSH key, a reset answers
/// <see cref="PanelOperationOutcome.NotSupported"/>, and no operation answers a password.
/// </remarks>
public sealed class OvhcloudProvisioningProvider : ProvisioningProviderBase, IVirtualServerListPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "ovhcloud";

    /// <summary>
    /// The host's transport, the only way the plugin reaches the platform.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the signatures, the waits and the usage figures are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Start, stop, reboot, suspend and unsuspend.
    /// </summary>
    private readonly OvhcloudPowerOperations _power;

    /// <summary>
    /// Create, terminate and rebuild.
    /// </summary>
    private readonly OvhcloudLifecycleOperations _lifecycle;

    /// <summary>
    /// Plan change and root password reset.
    /// </summary>
    private readonly OvhcloudMaintenanceOperations _maintenance;

    /// <summary>
    /// Usage, console, catalogues, listing and connection test.
    /// </summary>
    private readonly OvhcloudReadOperations _reads;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds no server data.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">The host's plugin-wide store, where the marks of the instances are kept.</param>
    public OvhcloudProvisioningProvider(
        IConfiguration configuration,
        ILogger<OvhcloudProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="store">The host's plugin-wide store.</param>
    /// <param name="time">The clock the signatures, the waits and the usage figures are measured on.</param>
    internal OvhcloudProvisioningProvider(
        IConfiguration configuration,
        ILogger<OvhcloudProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        var marks = new OvhcloudMarkStore(store);
        _power = new OvhcloudPowerOperations(logger, marks);
        _lifecycle = new OvhcloudLifecycleOperations(logger, marks);
        _maintenance = new OvhcloudMaintenanceOperations(logger, marks);
        _reads = new OvhcloudReadOperations(time, marks);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateServerAsync(
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<VirtualServerInstance>(),
            api => _lifecycle.CreateAsync(api, context, ConfiguredRegion(), ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StartServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _power.StartAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StopServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _power.StopAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RebootServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _power.RebootAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendServerAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _power.SuspendAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _power.UnsuspendAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateServerAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _lifecycle.TerminateAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildServerAsync(
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            api => _lifecycle.RebuildAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePlanAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnProjectAsync(context.Server, DeniedAction(), api => _maintenance.ChangePlanAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            api => _maintenance.ResetRootPasswordAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> CreateConsoleSessionAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<VirtualServerConsole>(),
            api => _reads.ConsoleAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> GetServerUsageAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<VirtualServerUsage>(),
            api => _reads.UsageAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerImage>>(),
            api => _reads.ListImagesAsync(api, ConfiguredRegion(), ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerPlan>>(),
            api => _reads.ListPlansAsync(api, ConfiguredRegion(), ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            api => _reads.TestConnectionAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListServersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return OnProjectAsync(
            context.Server,
            PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied),
            api => _reads.ListServersAsync(api, context.Cursor, ct));
    }

    /// <summary>
    /// Builds the answer of an operation that returns no value when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static PanelActionResult DeniedAction()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the answer of an operation that returns a value when the saved server cannot be called.
    /// </summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<T, PanelRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Reads the region setting.
    /// </summary>
    /// <returns>The region without surrounding spaces, or <see langword="null"/> when the setting is empty.</returns>
    private string? ConfiguredRegion()
    {
        return GetConfig(OvhcloudConfigKeys.Region)?.Trim();
    }

    /// <summary>
    /// Runs an operation against the project a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: a credential or the project id missing or malformed, no SSL, or a host
    /// name or port other than one of the API's. Nothing is sent then.
    /// </param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnProjectAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<IOvhcloudApi, Task<TResult>> run)
    {
        var endpoint = OvhcloudEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new OvhcloudApiClient(_transport.CreateClient(), endpoint, _time, Logger, OvhcloudLimits.Default));
    }
}
