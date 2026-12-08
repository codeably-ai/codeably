using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Startup;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: a chat account linked to a sign-in through a personal token whose id the link holds — replaced,
/// spent and refused codes, and what the page is shown.
/// </summary>
public sealed class ChatIdentityLinkTests : IDisposable
{
    private readonly ChatLinkRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatIdentityLink_SecondLinkSameChatUser_ReplacesFirstAndRevokesItsToken()
    {
        var first = await _rig.LinkAsync("U1", "alice");
        var code = await _rig.Codes().IssueAsync(new ChatAccount("slack", "U1"), CancellationToken.None);

        var second = await _rig.Confirmation().ConfirmAsync(_rig.Person("bob"), code!, "bob", CancellationToken.None);
        await _rig.Completion().CompleteAsync(new ChatAccount("slack", "U1"), second.Link!.ConfirmationCode!, CancellationToken.None);

        second.Status.Should().Be(200);
        (await _rig.Store().FindAsync(first, CancellationToken.None))!.RevokedAt.Should().NotBeNull(
            "the replaced link's token stands for nobody any more");
        var resolved = await _rig.Principals().OfAsync("slack", "U1", CancellationToken.None);
        resolved.Principal!.FindFirst("sub")!.Value.Should().Be("bob");
        resolved.Principal.PersonalTokenId().Should().NotBe(first);
    }

    [Fact]
    public async Task ChatLinkConfirm_ExpiredOrUsedCode_IsRefused()
    {
        await _rig.LinkAsync("U1", "alice");
        var used = await _rig.Confirmation().ConfirmAsync(_rig.Person("alice"), _rig.LastCode()!, "alice", CancellationToken.None);
        var code = await _rig.Codes().IssueAsync(new ChatAccount("slack", "U2"), CancellationToken.None);
        _rig.Clock.Now = _rig.Clock.Now.AddMinutes(31);

        var expired = await _rig.Confirmation().ConfirmAsync(_rig.Person("alice"), code!, "alice", CancellationToken.None);

        used.Status.Should().Be(410);
        expired.Status.Should().Be(410, "a code works for dialogue.chat_link_minutes, 30 by default");
        expired.Error.Should().Contain("expired or was used");
    }

    [Fact]
    public async Task ChatLinkConfirm_PersonalTokenCaller_IsRefused()
    {
        await _rig.Offer().OfferInDirectMessageAsync(new ChatAccount("slack", "U1"), "D1", CancellationToken.None);
        var token = new PersonalTokenPrincipal(_rig.Auth, _rig.Source()).Build(new PersonalTokenRecord(
            "aaaaaaaaaaaaaaaa", "alice", "alice", "ci", "act", [], [], [], DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(1), null, null, null, "k"));

        var answer = await _rig.Confirmation().ConfirmAsync(token, _rig.LastCode()!, "alice", CancellationToken.None);

        answer.Status.Should().Be(403);
        (await _rig.Confirmation().PreviewAsync(_rig.Person("alice"), _rig.LastCode()!, CancellationToken.None))
            .Status.Should().Be(200, "a refused caller spends no code");
    }

    [Fact]
    public async Task ChatLinkPreview_NamesThePlatformAndTheChatAccount()
    {
        await _rig.Offer().OfferInDirectMessageAsync(new ChatAccount("slack", "U1", "Ada"), "D1", CancellationToken.None);

        var answer = await _rig.Confirmation().PreviewAsync(_rig.Person("alice"), _rig.LastCode()!, CancellationToken.None);

        answer.Link.Should().BeEquivalentTo(new { Platform = "slack", ChatUserId = "U1", ChatUserName = "Ada", ConfirmationCode = (string?)null });
    }
}
