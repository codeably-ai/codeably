using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-07-a771a: the codeably admin conversation opens from chat — for a link whose token holds the admin assistant,
/// in a direct message; anything else is one line and no link. 2026-12-08-1ff0: only through the front desk's
/// OpenAdminNowAsync, never by a typed name.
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
    public async Task ChatConversationOpener_ProjectInAChannel_StillOpens()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Operator, PersonalTokenScopes.Assist);

        var said = await _rig.Opener().OpenNowAsync(Thread, person, "shop", null, "fix it", false, CancellationToken.None);

        said.Should().Be(new ChatThreadReplies().Opened("shop"), "only the admin conversation is kept to direct messages");
    }

    [Fact]
    public async Task ChatConversationOpener_DirectMessageAlreadyShowingAConversation_NamesItAndHowToFreeIt()
    {
        var person = _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);
        await _rig.Opener().OpenNowAsync(Thread, person, "shop", null, "fix it", true, CancellationToken.None);

        var said = await OpenAsync(person, directMessage: true);

        said.Should().Be(new ChatThreadReplies().AlreadyLinkedInDirectMessage("shop"));
        said.Should().Contain("shop").And.Contain("delete that conversation under Work it out").And.NotContain("new thread",
            "a direct message has no new threads");
        (await LinkAsync())!.Project.Should().Be("shop");
    }

    [Fact]
    public async Task ChatConversationOpener_InstallationNotEnforcing_OpensForAnyLinkedPerson()
    {
        using var rig = new ChatThreadRig();
        var person = rig.LinkToken("U1", "bob", BuiltInRoles.Operator, PersonalTokenScopes.Act);

        var said = await rig.Opener().OpenAdminNowAsync(Thread, person, "add project shop2", true, CancellationToken.None);

        said.Should().Be(new ChatThreadReplies().Opened(InstallationScope.Name), "without enforcement everyone counts, as on the dashboard");
    }

    // 2026-12-08-1ff0: no typed word reaches the admin conversation — /spec names projects only.
    [Theory]
    [InlineData("admin")]
    [InlineData(InstallationScope.Name)]
    public async Task ChatConversationOpener_SpecNamingTheInstallation_IsAnUnknownProject(string word)
    {
        _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);

        await _rig.Opener().OpenAsync(Message(directMessage: true),
            new SpecOpenCommand(word, Text: "which agents are configured?"), CancellationToken.None);

        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("Unknown project");
        await NothingHappenedAsync();
    }

    [Fact]
    public void ChatThreadReplies_Opened_SaysTheConversationRunsHereAndNeverTheStoredLabel()
    {
        var replies = new ChatThreadReplies();

        replies.Opened(InstallationScope.Name).Should().Contain("right here").And.Contain("keep writing")
            .And.NotContain(InstallationScope.Name);
        replies.Opened("shop").Should().Contain("right here").And.Contain("keep writing");
    }

    private static ChatThreadMessage Message(bool directMessage) =>
        new("slack", "D1", "T1", "U1", $"/spec {InstallationScope.Name}", IsDirectMessage: directMessage);

    private Task<string> OpenAsync(System.Security.Claims.ClaimsPrincipal person, bool directMessage) =>
        _rig.Opener().OpenAdminNowAsync(Thread, person, "add project shop2", directMessage, CancellationToken.None);

    private Task<AgentSmith.Infrastructure.Persistence.Entities.ChatThreadLink?> LinkAsync() =>
        _rig.Links().ForThreadAsync("slack", "T1", CancellationToken.None);

    private async Task NothingHappenedAsync()
    {
        (await LinkAsync()).Should().BeNull();
        _rig.Tools.Calls.Should().BeEmpty();
    }
}
