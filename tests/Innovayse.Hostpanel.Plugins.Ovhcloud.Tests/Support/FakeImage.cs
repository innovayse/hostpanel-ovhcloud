namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Support;

/// <summary>
/// One image the fake OVHcloud lists, as the documented <c>cloud.image.Image</c> describes it.
/// </summary>
/// <param name="Id">The id of the image.</param>
/// <param name="Name">The display name.</param>
/// <param name="Region">The region.</param>
/// <param name="Status">The status word.</param>
internal sealed record FakeImage(string Id, string Name, string Region, string Status);
