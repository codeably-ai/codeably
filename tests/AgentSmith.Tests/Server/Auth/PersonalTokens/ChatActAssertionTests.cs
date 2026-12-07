using System.Net;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Server.Security;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-12-06-d153b: chat's own tool calls carry a signed assertion naming the linked personal token. The route accepts
/// it as that token for sixty seconds, and refuses it once it expired, its signature is wrong or the token was revoked.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class ChatActAssertionTests(PersonalTokenAuthorityFixture fixture)
    : IClassFixture<PersonalTokenAuthorityFixture>
{
    [Fact]
    public async Task ChatActAssertion_FreshForALiveToken_IsAcceptedAsThatToken()
    {
        var id = await TokenAsync("act-fresh");
        using var scope = fixture.Server.Services.CreateScope();
        var context = Context(scope, Issuer().AuthorizationFor(id)!);

        var result = await context.AuthenticateAsync();

        result.Succeeded.Should().BeTrue();
        result.Principal!.PersonalTokenId().Should().Be(id);
        result.Properties!.ExpiresUtc.Should().BeCloseTo(DateTimeOffset.UtcNow.AddSeconds(60), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ChatActAssertion_Expired_IsRefused()
    {
        var id = await TokenAsync("act-expired");

        await RefusedAsync(Signed(id, DateTimeOffset.UtcNow.AddSeconds(-5)), TokenRefusals.Expired);
    }

    [Fact]
    public async Task ChatActAssertion_BadSignature_IsRefused()
    {
        var id = await TokenAsync("act-forged");
        var signed = Parsed(id, DateTimeOffset.UtcNow.AddSeconds(30));
        signed.Signature[0] ^= 0xFF;

        await RefusedAsync(signed.Reveal(), TokenRefusals.Signature);
    }

    [Fact]
    public async Task ChatActAssertion_RevokedToken_IsRefused()
    {
        var id = await TokenAsync("act-revoked");
        await fixture.Server.Services.GetRequiredService<IPersonalTokenStore>()
            .RevokeAsync(id, "operator", DateTimeOffset.UtcNow, CancellationToken.None);

        await RefusedAsync(Signed(id, DateTimeOffset.UtcNow.AddSeconds(30)), TokenRefusals.PersonalRevoked);
    }

    [Fact]
    public async Task ChatActAssertion_ExpiryBeyondItsLifetime_IsRefused()
    {
        var id = await TokenAsync("act-long");

        await RefusedAsync(Signed(id, DateTimeOffset.UtcNow.AddHours(1)), TokenRefusals.Malformed);
    }

    [Fact]
    public async Task ConversationList_ChatStartedConversation_IsListedForOwner()
    {
        var id = await TokenAsync("act-owner", "operator", PersonalTokenScopes.Act);
        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await ProjectScopeRows.SessionAsync(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>(),
                "s-act-owner", "d-act-owner", "shop", owner: "act-owner");

        var listed = await fixture.SendAsync(HttpMethod.Get, "/api/spec-dialog/conversations",
            Issuer().AuthorizationFor(id)!["Bearer ".Length..]);

        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listed.Content.ReadAsStringAsync()).Should().Contain("s-act-owner",
            "a conversation chat opens as the person is theirs on the dashboard");
    }

    private async Task<string> TokenAsync(string subject, string role = "reader", string scope = PersonalTokenScopes.Read) =>
        (await fixture.CreateAsync(fixture.Bearer(role, subject), scope)).Id;

    private ChatActAssertionIssuer Issuer() => fixture.Server.Services.GetRequiredService<ChatActAssertionIssuer>();

    private ChatActAssertionText Parsed(string id, DateTimeOffset expires)
    {
        var seconds = expires.ToUnixTimeSeconds();
        var signature = fixture.Server.Services.GetRequiredService<IChatActSignature>()
            .Sign(ChatActAssertionText.Payload(id, seconds))!;
        return new ChatActAssertionText(id, seconds, signature);
    }

    private string Signed(string id, DateTimeOffset expires) => Parsed(id, expires).Reveal();

    private static DefaultHttpContext Context(IServiceScope scope, string authorization)
    {
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Path = "/api/identity";
        context.Request.Headers.Authorization = authorization;
        return context;
    }

    private async Task RefusedAsync(string assertion, string refusal)
    {
        var refused = await fixture.SendAsync(HttpMethod.Get, "/api/identity", assertion);
        var requirements = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", assertion);

        refused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await requirements.Content.ReadAsStringAsync()).Should().Contain($"\"{refusal}\"");
    }
}
