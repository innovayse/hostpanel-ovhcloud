using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one OVHcloud Public Cloud project. Every method returns the value, or a clear, final
/// refusal as an <see cref="OvhcloudResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, any
/// other client error, an answer that is too large or too slow, a state change that does not happen in time) is thrown as
/// a <see cref="Domain.Exceptions.OvhcloudApiException"/>, as is an unreachable platform. A method that starts a change
/// returns only after the change has happened.
/// </summary>
public interface IOvhcloudApi
{
    /// <summary>
    /// Reads an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance, in canonical form.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance, or <c>NotFound</c> when the project holds none under the id.</returns>
    Task<OvhcloudResult<OvhcloudInstance>> GetInstanceAsync(string id, CancellationToken ct);

    /// <summary>
    /// Lists the instances of the project, in every region when <paramref name="region"/> is <see langword="null"/>.
    /// </summary>
    /// <param name="region">The region to narrow the list to, or <see langword="null"/> for all.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every instance; empty when there is none.</returns>
    Task<OvhcloudResult<IReadOnlyList<OvhcloudInstance>>> ListInstancesAsync(string? region, CancellationToken ct);

    /// <summary>
    /// Lists the flavors of the project, of one region or of every region.
    /// </summary>
    /// <param name="region">The region, or <see langword="null"/> for every region.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flavors as the platform lists them, unavailable ones included.</returns>
    Task<OvhcloudResult<IReadOnlyList<OvhcloudFlavor>>> ListFlavorsAsync(string? region, CancellationToken ct);

    /// <summary>
    /// Reads one flavor by its id.
    /// </summary>
    /// <param name="flavorId">The platform's id of the flavor.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flavor, or <c>NotFound</c>.</returns>
    Task<OvhcloudResult<OvhcloudFlavor>> GetFlavorAsync(string flavorId, CancellationToken ct);

    /// <summary>
    /// Lists the Linux images of a region.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images as the platform lists them, inactive ones included.</returns>
    Task<OvhcloudResult<IReadOnlyList<OvhcloudImage>>> ListImagesAsync(string region, CancellationToken ct);

    /// <summary>
    /// Reads one image by its id.
    /// </summary>
    /// <param name="imageId">The platform's id of the image; the client escapes it in the address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The image, or <c>NotFound</c>.</returns>
    Task<OvhcloudResult<OvhcloudImage>> GetImageAsync(string imageId, CancellationToken ct);

    /// <summary>
    /// Creates an instance and waits until it runs.
    /// </summary>
    /// <param name="instance">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it came up, or the refusal.</returns>
    Task<OvhcloudResult<OvhcloudInstance>> CreateInstanceAsync(OvhcloudNewInstance instance, CancellationToken ct);

    /// <summary>
    /// Powers an instance on and waits until it runs.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<OvhcloudResult> StartAsync(string id, CancellationToken ct);

    /// <summary>
    /// Powers an instance off and waits until it is off.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<OvhcloudResult> StopAsync(string id, CancellationToken ct);

    /// <summary>
    /// Restarts an instance with a soft reboot. The platform reports no state that is certain to be seen, so there is
    /// nothing to wait for.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<OvhcloudResult> RebootAsync(string id, CancellationToken ct);

    /// <summary>
    /// Deletes an instance and waits until the platform no longer holds it. OVHcloud bills an instance until this succeeds.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the project holds no such instance.</returns>
    Task<OvhcloudResult> DeleteInstanceAsync(string id, CancellationToken ct);

    /// <summary>
    /// Reinstalls an instance from an image, erasing its disk, and waits until it runs again.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="imageId">The id of the image in the instance's region.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<OvhcloudResult> ReinstallAsync(string id, string imageId, CancellationToken ct);

    /// <summary>
    /// Moves an instance to another flavor and waits until it is settled on it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="flavorId">The id of the flavor in the instance's region.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<OvhcloudResult> ResizeAsync(string id, string flavorId, CancellationToken ct);

    /// <summary>
    /// Opens a VNC console session on an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The absolute HTTPS address of the console, which is a secret, or the refusal.</returns>
    Task<OvhcloudResult<Uri>> OpenConsoleAsync(string id, CancellationToken ct);
}
