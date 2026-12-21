using System.Net;
using AgentSmith.Infrastructure.Persistence.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: a person's access token from their grant — refreshed as the connection's client at the
/// authority's tenant, the rotated refresh token stored in place, kept for half its life; invalid_grant expires the grant;
/// no other person's grant is used; no token is in a refusal.</summary>
public sealed class DelegatedTokensTests : IDisposable
{
    private readonly DelegatedRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task DelegatedTokens_Refresh_RotatedTokenStored()
    {
        var id = await _rig.GrantAsync("ann-person", "refresh-token-1");
        _rig.Entra.Answer = _ => StubHttp.Json(DelegatedRig.TokenAnswer("access-token-2", "refresh-token-2"));

        var token = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);

        token.Token!.Reveal().Should().Be("access-token-2");
        (await _rig.Secrets().RefreshTokenAsync(id, default))!.Reveal().Should().Be("refresh-token-2", "the rotated token replaces the used one");
        var sent = _rig.Entra.Requests.Should().ContainSingle().Which;
        sent.Url.Should().Be("https://login.microsoftonline.com/tenant-1/oauth2/v2.0/token");
        sent.Body.Should().Contain("grant_type=refresh_token").And.Contain("refresh_token=refresh-token-1")
            .And.Contain("client_id=client-1").And.Contain($"client_secret={DelegatedRig.ClientSecret}").And.Contain("Mail.Read.Shared offline_access");
    }

    [Fact]
    public async Task DelegatedTokens_WithinHalfItsLife_KeptAndNotRefreshed()
    {
        await _rig.GrantAsync("ann-person");
        _rig.Entra.Answer = _ => StubHttp.Json(DelegatedRig.TokenAnswer("access-token-2", "refresh-token-2", expiresIn: 3600));
        await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);
        _rig.Clock.Now = _rig.Clock.Now.AddMinutes(29);

        var again = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);

        again.Token!.Reveal().Should().Be("access-token-2");
        _rig.Entra.Requests.Should().ContainSingle("a token is kept for half its life");
        await using var db = _rig.Db();
        (await db.Set<DelegatedGrant>().SingleAsync()).LastUsedAtTicks.Should().Be(_rig.Clock.Now.UtcTicks);
    }

    [Fact]
    public async Task DelegatedTokens_InvalidGrant_MarksExpired()
    {
        await _rig.GrantAsync("ann-person");
        _rig.Entra.Answer = _ => StubHttp.Json("{\"error\":\"invalid_grant\",\"error_description\":\"AADSTS700082: The refresh token has expired.\"}", HttpStatusCode.BadRequest);

        var token = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);
        var again = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);

        token.Token.Should().BeNull();
        token.Refusal.Should().Contain("expired").And.Contain("Your connections");
        await using var db = _rig.Db();
        (await db.Set<DelegatedGrant>().SingleAsync()).State.Should().Be(DelegatedGrantStates.Expired);
        again.Token.Should().BeNull();
        _rig.Entra.Requests.Should().ContainSingle("an expired grant is not refreshed again");
    }

    [Fact]
    public async Task DelegatedTokens_OtherPersonsGrant_IsNotUsed()
    {
        await _rig.GrantAsync("bob-person");

        var token = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);

        token.Token.Should().BeNull();
        token.Refusal.Should().Contain("no live grant");
        _rig.Entra.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DelegatedTokens_AuthorityRefuses_RefusalNamesNoToken()
    {
        await _rig.GrantAsync("ann-person", "refresh-token-secret-1");
        _rig.Entra.Answer = _ => StubHttp.Json("{\"error\":\"invalid_client\",\"error_description\":\"AADSTS7000215: Invalid client secret.\"}", HttpStatusCode.Unauthorized);

        var token = await _rig.Tokens().AccessForAsync("ann-person", _rig.Mail, default);

        token.Refusal.Should().Contain("invalid_client").And.NotContain("refresh-token-secret-1").And.NotContain(DelegatedRig.ClientSecret);
        token.ToString().Should().NotContain("refresh-token-secret-1");
    }
}
