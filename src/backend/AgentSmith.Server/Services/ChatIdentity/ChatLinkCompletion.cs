using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Access;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-07-8c7f: a chat account finishes its link by typing, in its direct message, the six-digit code the link page
/// showed the person who confirmed. Every comparison first spends an attempt in one conditional update, so messages
/// that arrive together never get more than <c>dialogue.chat_link_attempts</c> guesses; the last miss voids the
/// confirmation. A match takes it once, issues the token from the grant taken on the page and stores the link.
/// </summary>
internal sealed class ChatLinkCompletion(
    IServiceScopeFactory scopes, ChatLinkConfirmationCodes confirmations, ChatLinkAvailability availability,
    PersonalTokenIssuer issuer, ChatLinkStore links, TimeProvider clock)
{
    /// <summary>What the typed code did; null when the text is no code or the account holds no pending confirmation.</summary>
    public async Task<ChatLinkCompletionResult?> CompleteAsync(ChatAccount account, string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (confirmations.Read(text) is not { } digits || !availability.CanResolve) return null;
        using var scope = scopes.CreateScope();
        var rows = scope.ServiceProvider.GetRequiredService<ChatLinkCodeRepository>();
        if (await rows.FindPendingAsync(account.Platform, account.ChatUserId, clock.GetUtcNow(), ct)
            is not { ConfirmationHash: { } sealedCode } row) return null;
        var max = availability.Attempts();
        if (!await rows.ReserveAttemptAsync(row.CodeHash, max, ct)) return await VoidAsync(rows, row, ct);
        if (!confirmations.Matches(row.CodeHash, digits, sealedCode)) return await MissAsync(rows, row, max, ct);
        // A last wrong guess that arrived beside it voided the confirmation first.
        return await rows.TakeConfirmedAsync(row.CodeHash, sealedCode, ct) ? await LinkAsync(row, ct) : ChatLinkCompletionResult.Voided;
    }

    private static async Task<ChatLinkCompletionResult> MissAsync(
        ChatLinkCodeRepository rows, ChatLinkCode row, int max, CancellationToken ct)
    {
        var spent = await rows.AttemptsAsync(row.CodeHash, ct) ?? max;
        if (spent < max) return new ChatLinkCompletionResult(ChatLinkCompletionOutcome.Missed, max - spent);
        return await VoidAsync(rows, row, ct);
    }

    private static async Task<ChatLinkCompletionResult> VoidAsync(ChatLinkCodeRepository rows, ChatLinkCode row, CancellationToken ct)
    {
        await rows.RemoveAsync(row.CodeHash, ct);
        return ChatLinkCompletionResult.Voided;
    }

    // CanResolve held the token store available before the take, so only a store failing now ends here.
    private async Task<ChatLinkCompletionResult> LinkAsync(ChatLinkCode row, CancellationToken ct)
    {
        if (JsonSerializer.Deserialize<ChatLinkGrant>(row.Grant!) is not { } grant)
            return new(ChatLinkCompletionOutcome.Failed, Detail: "The confirmation carries no grant.");
        var record = await issuer.IssueAsync(grant.Token, ct);
        await links.StoreAsync(ChatLinkCodes.View(row), grant.Token.OwnerSubject, record.Id, grant.By, ct);
        return new(ChatLinkCompletionOutcome.Linked, Detail: grant.Token.OwnerName);
    }
}
