using System.Text.Encodings.Web;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-06-d153b: authenticates a chat act assertion. The signature is checked first, then the expiry — past, or
/// further ahead than an assertion is ever minted for — and only then the token record it names is read, on every
/// request: a revoked, expired or retired-key token is refused as a presented personal token would be. The principal
/// is the one that token authenticates as, so permissions, project scope and ownership are the route's own.
/// 2026-12-07-8c7f: and a chat link must hold that token — an assertion stands for a chat account's link, never for
/// another token of the same person; to this scheme a token no link names is unknown.
/// </summary>
internal sealed class ChatActAssertionHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggers, UrlEncoder encoder,
    IChatActSignature signature, IPersonalTokenStore store, PersonalTokenPrincipal principals, RefusedToken refused,
    TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (PresentedCredential.Read(Context) is not { IsChatAct: true } credential) return AuthenticateResult.NoResult();
        if (ChatActAssertionText.Parse(credential.Token) is not { } assertion) return Refuse(TokenRefusals.Malformed);
        if (!signature.Verifies(ChatActAssertionText.Payload(assertion.TokenId, assertion.Expires), assertion.Signature))
            return Refuse(TokenRefusals.Signature);
        var now = clock.GetUtcNow();
        var expires = DateTimeOffset.FromUnixTimeSeconds(assertion.Expires);
        if (expires <= now) return Refuse(TokenRefusals.Expired);
        if (expires > now.Add(ChatActAssertionIssuer.Lifetime)) return Refuse(TokenRefusals.Malformed); // never minted here
        var record = await store.FindAsync(assertion.TokenId, Context.RequestAborted);
        if (Reason(record, now) is { } reason) return Refuse(reason);
        if (!await LinkedAsync(assertion.TokenId)) return Refuse(TokenRefusals.PersonalUnknown);
        var properties = new AuthenticationProperties { ExpiresUtc = expires, IssuedUtc = now };
        return AuthenticateResult.Success(new AuthenticationTicket(principals.Build(record!), properties, Scheme.Name));
    }

    // Without a database no chat link exists, so nothing holds the token.
    private async Task<bool> LinkedAsync(string tokenId) =>
        Context.RequestServices.GetService<ChatIdentityLinkRepository>() is { } links
        && await links.HoldsTokenAsync(tokenId, Context.RequestAborted);

    private static string? Reason(PersonalTokenRecord? record, DateTimeOffset now) => record switch
    {
        null => TokenRefusals.PersonalUnknown,
        { RetiredKey: true } => TokenRefusals.PersonalRetiredKey,
        { RevokedAt: not null } => TokenRefusals.PersonalRevoked,
        _ when record.Expires <= now => TokenRefusals.PersonalExpired,
        _ => null,
    };

    private AuthenticateResult Refuse(string reason)
    {
        refused.Record(Context, reason);
        return AuthenticateResult.Fail(reason);
    }
}
