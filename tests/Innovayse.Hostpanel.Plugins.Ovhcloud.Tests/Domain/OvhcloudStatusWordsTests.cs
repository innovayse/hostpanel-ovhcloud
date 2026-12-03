using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain;
using Innovayse.Hostpanel.Plugins.Ovhcloud.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Domain;

/// <summary>
/// The status words of <c>cloud.instance.InstanceStatusEnum</c>, read by their exact spelling.
/// </summary>
public sealed class OvhcloudStatusWordsTests
{
    /// <summary>
    /// Each documented word maps to the state the plugin acts on; a word in another case, a number or an unknown word
    /// is Blocked, so the plugin never acts on a state it does not understand.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The state.</param>
    [Theory]
    [InlineData("ACTIVE", OvhcloudInstanceStatus.Running)]
    [InlineData("SHUTOFF", OvhcloudInstanceStatus.Stopped)]
    [InlineData("STOPPED", OvhcloudInstanceStatus.Stopped)]
    [InlineData("BUILD", OvhcloudInstanceStatus.Changing)]
    [InlineData("REBUILD", OvhcloudInstanceStatus.Changing)]
    [InlineData("RESIZE", OvhcloudInstanceStatus.Changing)]
    [InlineData("VERIFY_RESIZE", OvhcloudInstanceStatus.Changing)]
    [InlineData("HARD_REBOOT", OvhcloudInstanceStatus.Changing)]
    [InlineData("DELETING", OvhcloudInstanceStatus.Changing)]
    [InlineData("DELETED", OvhcloudInstanceStatus.Deleted)]
    [InlineData("SOFT_DELETED", OvhcloudInstanceStatus.Deleted)]
    [InlineData("ERROR", OvhcloudInstanceStatus.Blocked)]
    [InlineData("RESCUE", OvhcloudInstanceStatus.Blocked)]
    [InlineData("SHELVED_OFFLOADED", OvhcloudInstanceStatus.Blocked)]
    [InlineData("SUSPENDED", OvhcloudInstanceStatus.Blocked)]
    [InlineData("active", OvhcloudInstanceStatus.Blocked)]
    [InlineData("1", OvhcloudInstanceStatus.Blocked)]
    [InlineData("ACTIVE,SHUTOFF", OvhcloudInstanceStatus.Blocked)]
    [InlineData(null, OvhcloudInstanceStatus.Blocked)]
    public void Parse_Word_GivesTheState(string? word, OvhcloudInstanceStatus expected)
    {
        Assert.Equal(expected, OvhcloudInstanceStatuses.Parse(word));
    }
}
