using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Startup;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: a linked chat account resolves to its person while the link's token lives, and to nobody once
/// it is revoked, expired or hashed under a retired master key.
/// </summary>
public sealed class ChatPrincipalsTests : IDisposable
{
    private readonly ChatLinkRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatPrincipals_RevokedToken_ResolvesNone()
    {
        var token = await _rig.LinkAsync("U1", "alice");
        await _rig.Store().RevokeAsync(token, "alice", _rig.Clock.Now, CancellationToken.None);

        var resolved = await _rig.Principals().OfAsync("slack", "U1", CancellationToken.None);
        await _rig.Offer().OfferInDirectMessageAsync(new ChatAccount("slack", "U1"), "D1", CancellationToken.None);

        resolved.Should().Be(ChatPrincipal.Ended);
        _rig.Sent.Last().Text.Should().Contain("has ended").And.Contain("/link-chat#link=", "the link is offered again");
    }

    [Fact]
    public async Task ChatPrincipals_ExpiredToken_ResolvesNone()
    {
        await _rig.LinkAsync("U1", "alice");
        _rig.Clock.Now = _rig.Clock.Now.AddDays(RoleMappingConfig.DefaultPersonalTokenMaxDays + 1);

        (await _rig.Principals().OfAsync("slack", "U1", CancellationToken.None)).Should().Be(ChatPrincipal.Ended);
    }

    [Fact]
    public async Task ChatPrincipals_TokenUnderRetiredKey_ResolvesNone()
    {
        await _rig.LinkAsync("U1", "alice");
        _rig.Key = ChatLinkRig.NewKey();

        (await _rig.Principals().OfAsync("slack", "U1", CancellationToken.None)).Should().Be(ChatPrincipal.Ended);
    }

    [Fact]
    public async Task ChatPrincipals_LinkedPerson_HoldsRunsControlAsTheirSignIn()
    {
        await _rig.LinkAsync("U1", "alice");
        var resolver = ResolverUnderTest.Over(_rig.Auth, new StoredMappingStub(null));

        var linked = await _rig.Principals().OfAsync("slack", "U1", CancellationToken.None);

        linked.State.Should().Be(ChatLinkState.Linked);
        resolver.Resolve(_rig.Person("alice")).Permissions.Should().Contain(Permissions.RunsControl);
        resolver.Resolve(linked.Principal!).Permissions.Should().Contain(Permissions.RunsControl,
            "the link's token, scope act, holds what its owner's sign-in holds of the operator bundle");
    }
}
