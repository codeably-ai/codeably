using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.ChatThreads;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-07-a771a: the installation's name opens the codeably admin conversation from chat — for a link whose token
/// holds the admin assistant, in a direct message, without a ticket; anything else is one line and no link.
/// </summary>
public sealed class ChatConversationOpenerTests : IDisposable
{
    private static readonly ChatThread Thread = new("slack", "D1", "T1", "U1");
    private readonly ChatThreadRig _rig = new() { Enforcing = true };

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatConversationOpener_InstallationByAssistAdminInDirectMessage_LinksAndOpens()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);

        var said = await OpenAsync(person, directMessage: true);

        said.Should().Be(new ChatThreadReplies().Opened(InstallationScope.Name));
        (await LinkAsync())!.Project.Should().Be(InstallationScope.Name);
        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Arguments["project"].Should().Be(InstallationScope.Name);
        call.Arguments["text"].Should().Be("add project shop2");
    }

    [Fact]
    public async Task ChatConversationOpener_InstallationByActScopedLink_RefusesAndWritesNoLink()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Act);

        var said = await OpenAsync(person, directMessage: true);

        said.Should().Be(new ChatThreadReplies().AdminOnly(), "a link made before keeps act, which holds no admin assistant");
        await NothingHappenedAsync();
    }

    [Fact]
    public async Task ChatConversationOpener_InstallationWithoutTheGrant_RefusesAndWritesNoLink()
    {
        var person = _rig.LinkToken("U1", "bob", BuiltInRoles.Operator, PersonalTokenScopes.Assist);

        var said = await OpenAsync(person, directMessage: true);

        said.Should().Be(new ChatThreadReplies().AdminOnly(), "a scope only narrows; an operator gains nothing");
        await NothingHappenedAsync();
    }

    [Fact]
    public async Task ChatConversationOpener_InstallationInAChannel_PointsToADirectMessageAndWritesNoLink()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);

        var said = await OpenAsync(person, directMessage: false);

        said.Should().Be(new ChatThreadReplies().AdminInDirectMessage());
        await NothingHappenedAsync();
    }

    [Fact]
    public async Task ChatConversationOpener_InstallationWithATicket_LinksWithoutIt()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);

        await OpenAsync(person, directMessage: true, ticket: "12");

        (await LinkAsync())!.TicketId.Should().BeNull("the admin conversation is about the installation, not a ticket");
        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments["ticket_id"].Should().BeNull();
    }

    [Fact]
    public async Task ChatConversationOpener_ProjectInAChannel_StillOpens()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Operator, PersonalTokenScopes.Assist);

        var said = await _rig.Opener().OpenNowAsync(Thread, person, "shop", null, "fix it", false, CancellationToken.None);

        said.Should().Be(new ChatThreadReplies().Opened("shop"), "only the admin conversation is kept to direct messages");
    }

    private Task<string> OpenAsync(System.Security.Claims.ClaimsPrincipal person, bool directMessage, string? ticket = null) =>
        _rig.Opener().OpenNowAsync(Thread, person, InstallationScope.Name, ticket, "add project shop2", directMessage,
            CancellationToken.None);

    private Task<AgentSmith.Infrastructure.Persistence.Entities.ChatThreadLink?> LinkAsync() =>
        _rig.Links().ForThreadAsync("slack", "T1", CancellationToken.None);

    private async Task NothingHappenedAsync()
    {
        (await LinkAsync()).Should().BeNull();
        _rig.Tools.Calls.Should().BeEmpty();
    }
}
