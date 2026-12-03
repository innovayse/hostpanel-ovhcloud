namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// One instance the fake OVHcloud holds, with the state a test can set and read.
/// </summary>
internal sealed class FakeInstance
{
    /// <summary>
    /// Gets or sets the id, a UUID in canonical form.
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Gets or sets the region.
    /// </summary>
    public string Region { get; set; } = FakeOvhcloud.Region;

    /// <summary>
    /// Gets or sets the id of the flavor.
    /// </summary>
    public required string FlavorId { get; set; }

    /// <summary>
    /// Gets or sets the id of the image.
    /// </summary>
    public required string ImageId { get; set; }

    /// <summary>
    /// Gets or sets the status word the platform shows now.
    /// </summary>
    public string Status { get; set; } = "ACTIVE";

    /// <summary>
    /// Gets or sets the status word the instance settles on once <see cref="ReadsLeft"/> reaches zero, or
    /// <see langword="null"/> when it is not changing.
    /// </summary>
    public string? Settles { get; set; }

    /// <summary>
    /// Gets or sets how many more reads show <see cref="Status"/> before the instance settles.
    /// </summary>
    public int ReadsLeft { get; set; }

    /// <summary>
    /// Gets or sets whether the instance disappears once it settles, for a delete.
    /// </summary>
    public bool Vanishes { get; set; }

    /// <summary>
    /// Gets or sets the public IPv4 address, or <see langword="null"/> while the platform shows none.
    /// </summary>
    public string? PublicIp { get; set; }

    /// <summary>
    /// Gets or sets the public IPv6 address, or <see langword="null"/>.
    /// </summary>
    public string? PublicIpv6 { get; set; }

    /// <summary>
    /// Gets or sets the outgoing traffic of the month in bytes.
    /// </summary>
    public long OutgoingTraffic { get; set; }

    /// <summary>
    /// Gets or sets the cloud-init user data of the create.
    /// </summary>
    public string UserData { get; set; } = string.Empty;

    /// <summary>
    /// Starts a change: the instance shows <paramref name="during"/> for a number of reads, then <paramref name="after"/>.
    /// </summary>
    /// <param name="during">The status word while it changes.</param>
    /// <param name="after">The status word it settles on.</param>
    /// <param name="reads">How many reads show <paramref name="during"/>.</param>
    public void Begin(string during, string after, int reads)
    {
        Status = during;
        Settles = after;
        ReadsLeft = reads;
    }
}
