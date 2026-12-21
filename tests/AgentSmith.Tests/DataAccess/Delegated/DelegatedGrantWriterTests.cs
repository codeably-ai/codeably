using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: Connect exchanges the person's own sign-in token on their behalf and keeps the refresh token
/// in the vault; a personal token is refused before anything is sent; Revoke deletes only the caller's own grant.</summary>
public sealed class DelegatedGrantWriterTests : IDisposable
{
    private readonly DelegatedRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task DelegatedGrantWriter_PersonalToken_Refused()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "ann-person"), new Claim(PersonalTokenClaims.TokenId, "pat-1")], PersonalTokenClaims.Scheme));

        var refusal = await _rig.Writer().ConnectAsync(user, new PresentedCredential("pat-text", false), "mailbox", default);

        refusal!.Status.Should().Be(403);
        refusal.Reason.Should().Contain("personal access token");
        _rig.Entra.Requests.Should().BeEmpty("nothing is exchanged");
    }

    [Fact]
    public async Task DelegatedGrantWriter_Connect_ExchangesOnBehalf_KeepsTheRefreshToken()
    {
        _rig.Entra.Answer = _ => StubHttp.Json(DelegatedRig.TokenAnswer("access-token-1", "refresh-token-1"));

        var refusal = await _rig.Writer().ConnectAsync(Person("ann-person"), new PresentedCredential("ann-sign-in-jwt", false), "mailbox", default);

        refusal.Should().BeNull();
        _rig.Entra.Requests.Should().ContainSingle().Which.Body.Should()
            .Contain("grant_type=urn:ietf:params:oauth:grant-type:jwt-bearer").And.Contain("assertion=ann-sign-in-jwt")
            .And.Contain("requested_token_use=on_behalf_of").And.Contain("client_id=client-1");
        await using var db = _rig.Db();
        var grant = await db.Set<DelegatedGrant>().SingleAsync();
        (grant.Principal, grant.Connection, grant.State).Should().Be(("ann-person", "mailbox", DelegatedGrantStates.Live));
        (await _rig.Secrets().RefreshTokenAsync(grant.Id, default))!.Reveal().Should().Be("refresh-token-1");
        (await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default)).Token!.Reveal().Should().Be("access-token-1");
        _rig.Entra.Requests.Should().ContainSingle("the access token Connect received is kept");
    }

    [Fact]
    public async Task DelegatedGrantWriter_ConnectionNotValid_RefusedNamingTheKey()
    {
        _rig.Auth = new() { Authority = "https://login.microsoftonline.com/tenant-1/v2.0", Audience = "another-client" };

        var refusal = await _rig.Writer().ConnectAsync(Person("ann-person"), new PresentedCredential("jwt", false), "mailbox", default);

        refusal!.Reason.Should().Contain("auth.audience");
        _rig.Entra.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DelegatedGrantWriter_RevokeOthersGrant_False_AndKept()
    {
        var id = await _rig.GrantAsync("bob-person");

        (await _rig.Writer().RevokeAsync(Person("ann-person"), id, default)).Should().BeFalse();

        (await _rig.Secrets().RefreshTokenAsync(id, default)).Should().NotBeNull();
    }

    [Fact]
    public async Task DelegatedGrantWriter_Revoke_DeletesGrantConsentsAndToken()
    {
        var id = await _rig.GrantAsync("ann-person");
        await _rig.Store().AddConsentAsync("ann-person", "mailbox", 7, 1, default);

        (await _rig.Writer().RevokeAsync(Person("ann-person"), id, default)).Should().BeTrue();

        await using var db = _rig.Db();
        (await db.Set<DelegatedGrant>().CountAsync(), await db.Set<DelegatedConsent>().CountAsync()).Should().Be((0, 0));
        (await _rig.Secrets().RefreshTokenAsync(id, default)).Should().BeNull();
    }

    internal static ClaimsPrincipal Person(string sub, params Claim[] extra) =>
        new(new ClaimsIdentity([new Claim("sub", sub), .. extra], "Bearer"));
}
