using System.Net;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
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
/// 2026-12-07-8c7f: or once no chat link holds the token.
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
    public async Task ChatActAssertion_TokenWithoutChatLink_IsRefused()
    {
        var id = await TokenAsync("act-unlinked", linked: false);

        await RefusedAsync(Signed(id, DateTimeOffset.UtcNow.AddSeconds(30)), TokenRefusals.PersonalUnknown);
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

    /// <summary>
    /// 2026-12-08-8126a: through the real route and its DI scope — a chat act bearer approving a configuration proposal,
    /// as a click on a card posted before this release would, is refused and the proposal keeps waiting for the dashboard.
    /// </summary>
    [Fact]
    public async Task ChatActApproval_OfAWaitingConfigProposal_RefusedAndStillWaits()
    {
        var id = await TokenAsync("act-cfg", BuiltInRoles.Admin, PersonalTokenScopes.Assist);
        var proposal = await ConfigProposalAsync("s-act-cfg", "d-act-cfg", owner: "act-cfg");

        var sent = await fixture.SendAsync(HttpMethod.Post, "/api/spec-dialog/messages",
            Issuer().AuthorizationFor(id)!["Bearer ".Length..],
            new { dialogId = "d-act-cfg", text = "approve", proposalId = proposal, source = "slack:T1" });
        await fixture.Dispatched.SettleAsync();

        sent.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
        (await StoredProposals.ByIdAsync(db, proposal))!.State.Should().Be(SpecDialogProposalClaim.Awaiting,
            "the chat act reached the decision path through the route's scope, so nothing was claimed");
        var open = await new SpecDialogDecisionHarness(db).Sessions.GetOpenByThreadAsync("dashboard", "d-act-cfg", default);
        open!.Transcript.Should().Contain(t => t.Text == SpecDialogApprovalRefusal.ConfigFromChat);
    }

    private async Task<string> ConfigProposalAsync(string sessionId, string dialogId, string owner)
    {
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
        await ProjectScopeRows.SessionAsync(db, sessionId, dialogId, InstallationScope.Name, owner: owner);
        var harness = new SpecDialogDecisionHarness(db);
        var state = await harness.Sessions.GetOpenByThreadAsync("dashboard", dialogId, default);
        await harness.Flow().HandleAsync(state!,
            new ConfigChangeOutcome([new ConfigChangeItem(ConfigChangeItem.Upsert, "connections", "github", "{}", null)]), default);
        return (await harness.Outcomes.ReadAsync("dashboard", dialogId, default)).ProposalId!;
    }

    // 2026-12-07-8c7f: an assertion stands only for a chat link's token, so the token is linked unless a case says not.
    private async Task<string> TokenAsync(
        string subject, string role = "reader", string scope = PersonalTokenScopes.Read, bool linked = true)
    {
        var id = (await fixture.CreateAsync(fixture.Bearer(role, subject), scope)).Id;
        if (!linked) return id;
        await using var services = fixture.Server.Services.CreateAsyncScope();
        var db = services.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
        db.Add(new ChatIdentityLink { Platform = "slack", ChatUserId = subject, Subject = subject, TokenId = id, LinkedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return id;
    }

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
