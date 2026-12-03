using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Domain;

/// <summary>
/// The value rules: names, regions, references, mark keys and flavor sizes.
/// </summary>
public sealed class OvhcloudValuesTests
{
    /// <summary>
    /// A name is a lower case host name label of 1 to 63 characters.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData("web-0142", true)]
    [InlineData("a", true)]
    [InlineData("Web", false)]
    [InlineData("-web", false)]
    [InlineData("web-", false)]
    [InlineData("web.example", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Names_IsValid_AcceptsHostNameLabels(string? name, bool valid)
    {
        Assert.Equal(valid, OvhcloudNames.IsValid(name));
    }

    /// <summary>
    /// A name of 64 characters is one too long.
    /// </summary>
    [Fact]
    public void Names_IsValid_RefusesMoreThanOneLabel()
    {
        Assert.True(OvhcloudNames.IsValid(new string('a', 63)));
        Assert.False(OvhcloudNames.IsValid(new string('a', 64)));
    }

    /// <summary>
    /// A region is upper case letters, digits and hyphens that start with a letter.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData("GRA11", true)]
    [InlineData("EU-WEST-PAR", true)]
    [InlineData("gra11", false)]
    [InlineData("1GRA", false)]
    [InlineData("GRA11&x=1", false)]
    [InlineData("G", false)]
    [InlineData(null, false)]
    public void Regions_IsValid_AcceptsRegionNames(string? region, bool valid)
    {
        Assert.Equal(valid, OvhcloudRegions.IsValid(region));
    }

    /// <summary>
    /// A reference is a UUID, read in any case and written back in canonical lower case; anything else names nothing.
    /// </summary>
    [Fact]
    public void References_TryParse_ReadsUuidsOnly()
    {
        Assert.True(OvhcloudReferences.TryParse("9B1D3F2A-0C4E-4D6F-8A1B-000000000001", out var id));
        Assert.Equal("9b1d3f2a-0c4e-4d6f-8a1b-000000000001", id);
        Assert.False(OvhcloudReferences.TryParse("../instance", out _));
        Assert.False(OvhcloudReferences.TryParse("{9b1d3f2a-0c4e-4d6f-8a1b-000000000001}", out _));
        Assert.False(OvhcloudReferences.TryParse(null, out _));
    }

    /// <summary>
    /// A mark key is the prefix, the id and the word of the mark, within the store's key rules.
    /// </summary>
    [Fact]
    public void MarkKeys_For_NamesTheMarkByItsWord()
    {
        var key = OvhcloudMarkKeys.For("9b1d3f2a-0c4e-4d6f-8a1b-000000000001", OvhcloudMark.Suspended);

        Assert.Equal("instance:9b1d3f2a-0c4e-4d6f-8a1b-000000000001:suspended", key);
        Assert.Matches("^[A-Za-z0-9._:-]{1,200}$", key);
    }

    /// <summary>
    /// A flavor's memory is read in GiB, its disk in GB, and it can be ordered only in stock and within the quota.
    /// </summary>
    [Fact]
    public void Flavor_SizesAndOrdering_FollowTheDocumentedUnits()
    {
        var flavor = new OvhcloudFlavor("id", "b3-8", "GRA11", "linux", 2, 8, 50, true, 1);

        Assert.Equal(8L * 1024 * 1024 * 1024, flavor.MemoryBytes);
        Assert.Equal(50_000_000_000L, flavor.DiskBytes);
        Assert.True(flavor.CanOrder);
        Assert.False((flavor with { Available = false }).CanOrder);
        Assert.False((flavor with { Quota = 0 }).CanOrder);
    }
}
