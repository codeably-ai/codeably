using System.Security.Claims;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Access;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: the link page's two acts. A preview names what a code links; a confirmation spends the code and
/// issues a personal token in the signed-in person's name — scope act, <c>role_mapping.personal_token_max_days</c>,
/// labelled with the platform — and stores the link by the token's id. Only a signed-in person confirms: a token never
/// mints a token.
/// </summary>
internal sealed class ChatLinkConfirmation(
    OwnPersonalTokens own, IPersonalTokenStore tokens, PersonalTokenIssuer issuer, RoleMappingSource mapping,
    ChatLinkCodes codes, ChatLinkStore links, ChatLinkReplies replies)
{
    internal const string Gone = "This link has expired or was used already. Send the bot a direct message for a new one.";

    public async Task<ChatLinkAnswer> PreviewAsync(ClaimsPrincipal caller, string code, CancellationToken ct)
    {
        if (Refusal(caller) is { } refusal) return refusal;
        return await codes.PeekAsync(code, ct) is { } link
            ? ChatLinkAnswer.Of(link) : ChatLinkAnswer.Refused(StatusCodes.Status410Gone, Gone);
    }

    public async Task<ChatLinkAnswer> ConfirmAsync(ClaimsPrincipal caller, string code, string by, CancellationToken ct)
    {
        if (Refusal(caller) is { } refusal) return refusal;
        if (await codes.TakeAsync(code, ct) is not { } link) return ChatLinkAnswer.Refused(StatusCodes.Status410Gone, Gone);
        var request = new PersonalTokenRequest(
            replies.Name(link.Platform), PersonalTokenScopes.Act, mapping.Current().Mapping.PersonalTokenMaxDays);
        var issue = await issuer.IssueAsync(caller, request, ct);
        if (issue.Error is { } error) return ChatLinkAnswer.Refused(issue.Status, error);
        var tokenId = issue.Record!.Id;
        await links.StoreAsync(link, OwnPersonalTokens.SubjectOf(caller)!, tokenId, by, ct);
        return ChatLinkAnswer.Of(link with { TokenId = tokenId });
    }

    private ChatLinkAnswer? Refusal(ClaimsPrincipal caller)
    {
        if (own.Refusal(caller) is { Error: { } error } refused) return ChatLinkAnswer.Refused(refused.Status, error);
        return tokens.Unavailable is { } unavailable ? ChatLinkAnswer.Refused(StatusCodes.Status409Conflict, unavailable) : null;
    }
}
