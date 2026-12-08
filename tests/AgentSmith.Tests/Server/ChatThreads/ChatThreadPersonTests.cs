using AgentSmith.Server.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-07-a771b: an unlinked person on an installation without a dashboard address is told where an administrator
/// sets it, in a direct message and in a channel alike; a linked person is resolved as before.
/// </summary>
public sealed class ChatThreadPersonTests : IDisposable
{
    private const string SettingsField = "Settings > Workflow > Dialogue > Dashboard address";
    private readonly ChatThreadRig _rig = new();

    public ChatThreadPersonTests() => _rig.DashboardUrl = null;

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatThreadPerson_UnlinkedDirectMessageWithoutDashboardAddress_IsToldWhereToSetIt()
    {
        var person = await ResolveAsync("U9", offered: true);

        person.Should().BeNull();
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain(SettingsField);
    }

    [Fact]
    public async Task ChatThreadPerson_UnlinkedChannelMentionWithoutDashboardAddress_IsToldWhereToSetIt()
    {
        var person = await ResolveAsync("U9", offered: false);

        person.Should().BeNull();
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain(SettingsField);
    }

    [Fact]
    public async Task ChatThreadPerson_LinkedPersonWithoutDashboardAddress_IsResolved()
    {
        var alice = _rig.Link("U1", "alice");

        var person = await ResolveAsync("U1", offered: false);

        person.Should().BeSameAs(alice);
        _rig.Slack.Posts.Should().BeEmpty();
    }

    private Task<System.Security.Claims.ClaimsPrincipal?> ResolveAsync(string user, bool offered) =>
        _rig.Person().ResolveAsync(new ChatThread("slack", "C1", "T1", user), new ChatAccount("slack", user), offered,
            CancellationToken.None);
}
