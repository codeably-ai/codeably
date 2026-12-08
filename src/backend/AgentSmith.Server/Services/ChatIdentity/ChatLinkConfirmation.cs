using System.Security.Claims;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Access;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: the link page's two acts. A preview names what a code links; a confirmation is the signed-in
/// person's half of the link. Only a signed-in person confirms: a token never mints a token.
/// 2026-12-07-8c7f: a confirmation issues nothing. It takes the grant a token would carry — scope act,
/// <c>role_mapping.personal_token_max_days</c>, labelled with the platform — and answers with a six-digit code; the
/// token is issued, and the link stored, only when the chat account types that code in its direct message. A link sent
/// to someone else therefore links nothing unless they hand the code back to the chat account.
/// 2026-12-07-a771a: the scope is assist — act plus the admin assistant.
/// </summary>
internal sealed class ChatLinkConfirmation(
    OwnPersonalTokens own, IPersonalTokenStore tokens, PersonalTokenIssuer issuer, RoleMappingSource mapping,
    ChatLinkCodes codes, ChatLinkReplies replies)
{
    internal const string Gone = "This link has expired or was used already. Send the bot a direct message for a new one.";

    public async Task<ChatLinkAnswer> PreviewAsync(ClaimsPrincipal caller, string code, CancellationToken ct)
    {
        if (Refusal(caller) is { } refusal) return refusal;
        return await codes.PeekAsync(code, ct) is { } link ? ChatLinkAnswer.Of(link) : GoneAnswer;
    }

    public async Task<ChatLinkAnswer> ConfirmAsync(ClaimsPrincipal caller, string code, string by, CancellationToken ct)
    {
        if (Refusal(caller) is { } refusal) return refusal;
        if (await codes.PeekAsync(code, ct) is not { } link) return GoneAnswer;
        var request = new PersonalTokenRequest(
            replies.Name(link.Platform), PersonalTokenScopes.Assist, mapping.Current().Mapping.PersonalTokenMaxDays);
        var (grant, refused) = issuer.Grant(caller, request);
        if (grant is null) return ChatLinkAnswer.Refused(refused!.Status, refused.Error!);
        return await codes.ConfirmAsync(code, new ChatLinkGrant(grant, by), ct) is { } confirmed
            ? ChatLinkAnswer.Of(confirmed) : GoneAnswer;
    }

    private static ChatLinkAnswer GoneAnswer => ChatLinkAnswer.Refused(StatusCodes.Status410Gone, Gone);

    private ChatLinkAnswer? Refusal(ClaimsPrincipal caller)
    {
        if (own.Refusal(caller) is { Error: { } error } refused) return ChatLinkAnswer.Refused(refused.Status, error);
        return tokens.Unavailable is { } unavailable ? ChatLinkAnswer.Refused(StatusCodes.Status409Conflict, unavailable) : null;
    }
}
