namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// One flavor the fake OVHcloud lists, as the documented <c>cloud.flavor.Flavor</c> describes it.
/// </summary>
/// <param name="Id">The id of the flavor.</param>
/// <param name="Name">The flavor name.</param>
/// <param name="Region">The region.</param>
/// <param name="OsType">The operating system family.</param>
/// <param name="Vcpus">The virtual processors.</param>
/// <param name="Ram">The memory in GiB.</param>
/// <param name="Disk">The disk in GB.</param>
/// <param name="Available">Whether it is in stock.</param>
/// <param name="Quota">How many more instances the quota allows.</param>
internal sealed record FakeFlavor(
    string Id,
    string Name,
    string Region,
    string OsType,
    int Vcpus,
    long Ram,
    long Disk,
    bool Available,
    long Quota);
