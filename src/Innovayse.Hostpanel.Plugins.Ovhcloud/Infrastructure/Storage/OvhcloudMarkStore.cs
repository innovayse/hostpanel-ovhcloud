using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Storage;

/// <summary>
/// Keeps the marks of the instances in the host's plugin store. A mark is a key that is present or absent, named by
/// <see cref="OvhcloudMarkKeys"/>.
/// </summary>
internal sealed class OvhcloudMarkStore : IOvhcloudMarks
{
    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the store of marks.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public OvhcloudMarkStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSetAsync(string id, OvhcloudMark mark, CancellationToken ct)
    {
        return await _store.GetAsync(OvhcloudMarkKeys.For(id, mark), ct) is not null;
    }

    /// <inheritdoc/>
    public async Task SetAsync(string id, OvhcloudMark mark, bool present, CancellationToken ct)
    {
        var key = OvhcloudMarkKeys.For(id, mark);
        if (present)
        {
            await _store.SetAsync(key, OvhcloudMarkKeys.SetValue, ct);
        }
        else
        {
            _ = await _store.RemoveAsync(key, ct);
        }
    }

    /// <inheritdoc/>
    public async Task ClearAsync(string id, CancellationToken ct)
    {
        foreach (var mark in Enum.GetValues<OvhcloudMark>())
        {
            _ = await _store.RemoveAsync(OvhcloudMarkKeys.For(id, mark), ct);
        }
    }
}
