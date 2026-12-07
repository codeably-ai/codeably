using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: the link codes — issued to a chat account, read by the link page. One scope per operation, as the
/// token store does. A code works for <c>dialogue.chat_link_minutes</c>; while one works, the account is sent no second.
/// 2026-12-07-8c7f: the page's confirmation no longer spends a code on a token; it turns it into a pending confirmation
/// that the chat account finishes by typing the six-digit code it is given.
/// </summary>
internal sealed class ChatLinkCodes(
    IServiceScopeFactory scopes, ChatLinkCodeMint mint, ChatLinkConfirmationCodes confirmations,
    ChatLinkAvailability availability, TimeProvider clock)
{
    /// <summary>A new code for the account, or null while a code it was sent still works.</summary>
    public async Task<string?> IssueAsync(ChatAccount account, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(account);
        var now = clock.GetUtcNow();
        using var scope = scopes.CreateScope();
        var rows = scope.ServiceProvider.GetRequiredService<ChatLinkCodeRepository>();
        if (await rows.HasLiveAsync(account.Platform, account.ChatUserId, now, ct)) return null;
        var text = mint.Mint();
        await rows.AddAsync(new ChatLinkCode
        {
            CodeHash = text.Hash, Platform = account.Platform, ChatUserId = account.ChatUserId,
            ChatUserName = Fitted(account.ChatUserName), ExpiresAt = now.AddMinutes(availability.CodeMinutes()),
        }, now, ct);
        return text.Code;
    }

    /// <summary>What the code links while it works and is not confirmed yet; null otherwise.</summary>
    public async Task<ChatLinkView?> PeekAsync(string code, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<ChatLinkCodeRepository>()
            .FindLiveAsync(mint.HashOf(code), clock.GetUtcNow(), ct);
        return row is null ? null : View(row);
    }

    /// <summary>Confirms the code with the grant its token will carry: what it links and the six-digit code the chat
    /// account types; null when the code is unknown, expired or confirmed already, or no master key can seal it.</summary>
    public async Task<ChatLinkView?> ConfirmAsync(string code, ChatLinkGrant grant, CancellationToken ct)
    {
        var (hash, digits, now) = (mint.HashOf(code), confirmations.Mint(), clock.GetUtcNow());
        if (confirmations.HashOf(hash, digits) is not { } sealedCode) return null;
        var expires = now.AddMinutes(availability.CodeMinutes());
        using var scope = scopes.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<ChatLinkCodeRepository>()
            .ConfirmAsync(hash, sealedCode, JsonSerializer.Serialize(grant), now, expires, ct);
        return row is null ? null : View(row) with { ExpiresAt = expires, ConfirmationCode = digits };
    }

    /// <summary>Drops a code that never reached its account, so the next message is sent a new one.</summary>
    public async Task ForgetAsync(string code, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ChatLinkCodeRepository>().RemoveAsync(mint.HashOf(code), ct);
    }

    // A display name is shown, not matched, so a longer one is cut to the column rather than refused.
    private static string Fitted(string? name) =>
        name is null ? string.Empty : name.Length <= PersistenceLimits.IndexedString ? name : name[..PersistenceLimits.IndexedString];

    internal static ChatLinkView View(ChatLinkCode row) =>
        new(row.Platform, row.ChatUserId, row.ChatUserName.Length > 0 ? row.ChatUserName : null, row.ExpiresAt);
}
