namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;

/// <summary>
/// A flavor (a plan) of one region, as the plugin reads it. The host knows a plan by its <see cref="Name"/>, such as
/// <c>b3-8</c>, which is the same in every region; the <see cref="Id"/> differs from region to region.
/// </summary>
/// <param name="Id">The platform's id of the flavor in its region.</param>
/// <param name="Name">The flavor name, the plan name the host stores.</param>
/// <param name="Region">The region the flavor belongs to.</param>
/// <param name="OsType">The operating system family the flavor runs, <c>linux</c> or <c>windows</c>.</param>
/// <param name="Vcpus">The number of virtual processors.</param>
/// <param name="RamGibibytes">The memory, in GiB as the API documents <c>ram</c>.</param>
/// <param name="DiskGigabytes">The disk size, in GB as the plugin reads <c>disk</c> (see the README).</param>
/// <param name="Available">Whether the platform has the flavor in stock (<c>available</c>).</param>
/// <param name="Quota">How many more instances of the flavor the project's quota allows (<c>quota</c>).</param>
public sealed record OvhcloudFlavor(
    string Id,
    string Name,
    string Region,
    string OsType,
    int Vcpus,
    long RamGibibytes,
    long DiskGigabytes,
    bool Available,
    long Quota)
{
    /// <summary>
    /// The bytes in one GiB.
    /// </summary>
    public const long BytesPerGibibyte = 1024L * 1024L * 1024L;

    /// <summary>
    /// The bytes in one GB.
    /// </summary>
    public const long BytesPerGigabyte = 1000L * 1000L * 1000L;

    /// <summary>
    /// Gets the memory in bytes.
    /// </summary>
    public long MemoryBytes => RamGibibytes * BytesPerGibibyte;

    /// <summary>
    /// Gets the disk size in bytes.
    /// </summary>
    public long DiskBytes => DiskGigabytes * BytesPerGigabyte;

    /// <summary>
    /// Gets whether a new instance of the flavor can be ordered now: in stock and within the project's quota.
    /// </summary>
    public bool CanOrder => Available && Quota > 0;
}
