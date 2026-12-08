using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Startup;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: the link goes into a direct message once per working code; a channel is asked for one once per
/// account; the key probe tells chat-link tokens apart.
/// </summary>
public sealed class ChatLinkOfferTests : IDisposable
{
    private readonly ChatLinkRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatLinkOffer_ChannelLine_SentOncePerUser()
    {
        var account = new ChatAccount("slack", "U1");

        var first = await _rig.Offer().ForChannelAsync(account, CancellationToken.None);
        var second = await _rig.Offer().ForChannelAsync(account, CancellationToken.None);

        first.Should().Contain("send me a direct message").And.NotContain("link=", "no link goes into a channel");
        second.Should().BeNull();
        (await _rig.Offer().ForChannelAsync(new ChatAccount("slack", "U2"), CancellationToken.None)).Should().NotBeNull();
    }

    [Fact]
    public async Task ChatLinkOffer_DirectMessage_SentOncePerWorkingCode()
    {
        var account = new ChatAccount("slack", "U1");

        await _rig.Offer().OfferInDirectMessageAsync(account, "D1", CancellationToken.None);
        await _rig.Offer().OfferInDirectMessageAsync(account, "D1", CancellationToken.None);
        _rig.Clock.Now = _rig.Clock.Now.AddMinutes(31);
        await _rig.Offer().OfferInDirectMessageAsync(account, "D1", CancellationToken.None);

        _rig.Sent.Should().HaveCount(2, "once per working code, and again after it expired");
        _rig.Sent[0].Text.Should().StartWith("Link this Slack account").And.Contain("https://codeably.example/link-chat#link=")
            .And.Contain("The link works for 30 minutes.").And.NotContain("dialogue.");
    }

    [Fact]
    public async Task KeyProbe_ChatLinkTokenUnderPreviousKey_IsSaidApartFromTheRehashLine()
    {
        await _rig.LinkAsync("U1", "alice");
        (_rig.PreviousKey, _rig.Key) = (_rig.Key, ChatLinkRig.NewKey());

        var findings = await new PersonalTokenKeyProbe(_rig.Store(), TimeProvider.System).ProbeAsync(CancellationToken.None);

        findings.Should().ContainSingle().Which.Reason.Should().Contain("chat link").And.Contain("not re-hashed");
    }
}
