using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

/// <summary>
/// Waits for an instance to reach a state. It reads the instance, then every <see cref="OvhcloudPolling.IntervalSeconds"/>
/// seconds again, until the state is reached or the given time has passed on the clock. An instance that has not reached
/// the state by then, that cannot be read, or that falls into a state the plugin does not act on, is thrown, because what
/// the change left behind is not known and the host retries the operation, which is safe because every operation is
/// idempotent or retried only after an unfinished call.
/// </summary>
internal sealed class OvhcloudWaiter
{
    /// <summary>
    /// Reads one instance.
    /// </summary>
    private readonly Func<string, CancellationToken, Task<OvhcloudResult<OvhcloudInstance>>> _read;

    /// <summary>
    /// The clock the pauses between two reads and the time of the whole wait are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="read">Reads one instance by its id.</param>
    /// <param name="time">The clock the pauses and the time of the wait are measured on.</param>
    public OvhcloudWaiter(Func<string, CancellationToken, Task<OvhcloudResult<OvhcloudInstance>>> read, TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    /// <summary>
    /// Waits until an instance is in the wanted state, accepting that state only after the change has been seen to begin
    /// when <paramref name="began"/> asks for it. A platform can show the state from before a change for a moment after it
    /// accepted the call, and that state can already be the wanted one (a reinstalled instance runs before and after).
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <param name="began">Tells whether an instance shows the change has begun.</param>
    /// <param name="reached">Tells whether an instance is in the wanted state.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it reached the state.</returns>
    /// <exception cref="OvhcloudApiException">
    /// The instance could not be read, fell into an error or another state the plugin does not act on, never showed the
    /// change, or did not reach the state in time.
    /// </exception>
    public async Task<OvhcloudInstance> WaitForAsync(
        string id,
        string operation,
        Func<OvhcloudInstance, bool> began,
        Func<OvhcloudInstance, bool> reached,
        TimeSpan patience,
        CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        var changing = false;
        while (true)
        {
            var read = await _read(id, ct);
            if (read.Failure is not null)
            {
                throw new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, operation, "the instance could not be read while waiting");
            }

            changing = changing || began(read.Value);
            if (changing && reached(read.Value))
            {
                return read.Value;
            }

            if (read.Value.Status is OvhcloudInstanceStatus.Blocked or OvhcloudInstanceStatus.Deleted)
            {
                throw new OvhcloudApiException(
                    OvhcloudApiFailureKind.Unsettled,
                    operation,
                    "the instance fell into a state the plugin does not act on");
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new OvhcloudApiException(
                    OvhcloudApiFailureKind.Unsettled,
                    operation,
                    changing ? "the instance did not reach the wanted state in time" : "the instance did not show the change in time");
            }

            await Task.Delay(OvhcloudPolling.Interval, _time, ct);
        }
    }

    /// <summary>
    /// Waits until the platform itself answers that an instance does not exist, or shows it as deleted.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the deletion, for the exception.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the instance is gone.</returns>
    /// <exception cref="OvhcloudApiException">The instance could not be read, or still exists after the time has passed.</exception>
    public async Task WaitUntilGoneAsync(string id, string operation, TimeSpan patience, CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        while (true)
        {
            var read = await _read(id, ct);
            if (read.Failure == OvhcloudFailure.NotFound
                || (read.Failure is null && read.Value.Status == OvhcloudInstanceStatus.Deleted))
            {
                return;
            }

            if (read.Failure is not null)
            {
                throw new OvhcloudApiException(OvhcloudApiFailureKind.Unexpected, operation, "the instance could not be read while waiting");
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new OvhcloudApiException(OvhcloudApiFailureKind.Unsettled, operation, "the instance still exists");
            }

            await Task.Delay(OvhcloudPolling.Interval, _time, ct);
        }
    }
}
