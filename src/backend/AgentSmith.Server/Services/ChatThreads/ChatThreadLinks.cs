using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the chat thread links, read in a scope of their own. A dialog is found by the conversation open
/// under it — the link bound to that session — or, before the first lookup found one, by the dialog id minted at open,
/// which this lookup then binds. A thread reads its conversation's dialog id through the session every time, so a
/// resume onto another dialog keeps the thread.
/// </summary>
internal sealed class ChatThreadLinks(IServiceScopeFactory scopes)
{
    public Task<ChatThreadLink?> ForThreadAsync(string platform, string threadId, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, ChatThreadLink?>(r => r.FindByThreadAsync(platform, threadId, ct));

    public Task<bool> AddAsync(ChatThreadLink link, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, bool>(r => r.AddAsync(link, ct));

    /// <summary>2026-12-06-d153d: takes back a link whose conversation could not be opened.</summary>
    public Task<bool> RemoveUnboundAsync(ChatThreadLink link, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, bool>(r => r.RemoveUnboundAsync(link.Id, ct));

    /// <summary>The thread a dialog's output is mirrored into, or null when no thread shows it.</summary>
    public async Task<ChatThreadTarget?> ForDialogAsync(string dialogId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var links = scope.ServiceProvider.GetRequiredService<ChatThreadLinkRepository>();
        var session = await scope.ServiceProvider.GetRequiredService<SpecDialogSessionRepository>()
            .GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct);
        if (session is not null && await links.FindBySessionAsync(session.SessionId, ct) is { } bound)
            return new ChatThreadTarget(bound, JustBound: false);
        if (await links.FindUnboundByDialogAsync(dialogId, ct) is not { } minted) return null;
        if (session is null || !await links.BindAsync(minted.Id, session.SessionId, ct))
            return new ChatThreadTarget(minted, JustBound: false);
        minted.SessionId = session.SessionId;
        return new ChatThreadTarget(minted, JustBound: true);
    }

    /// <summary>The dialog id a bound link's conversation is open under now, or null when it is closed.</summary>
    public async Task<string?> CurrentDialogAsync(string sessionId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var session = await scope.ServiceProvider.GetRequiredService<SpecDialogSessionRepository>()
            .GetBySessionIdAsync(sessionId, ct);
        return session is { IsOpen: true, Platform: DispatcherDefaults.PlatformDashboard } ? session.ThreadId : null;
    }

    /// <summary>
    /// Frees a thread whose conversation is closed, so /spec can link it again — a direct message is one thread for
    /// good. False while the thread still shows an open or not yet opened conversation.
    /// </summary>
    public async Task<bool> FreeIfClosedAsync(ChatThreadLink link, CancellationToken ct) =>
        link.SessionId is { } sessionId && await CurrentDialogAsync(sessionId, ct) is null
        && await InScopeAsync<ChatThreadLinkRepository, bool>(r => r.RemoveAsync(link.Id, sessionId, ct));

    /// <summary>2026-12-08-8126b: takes a link away, bound or not — the thread stops showing its conversation.</summary>
    public Task<bool> RemoveAsync(ChatThreadLink link, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, bool>(r => link.SessionId is { } sessionId
            ? r.RemoveAsync(link.Id, sessionId, ct) : r.RemoveUnboundAsync(link.Id, ct));

    public Task SetCardAsync(ChatThreadLink link, string messageId, string proposalId, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, bool>(async r =>
        {
            await r.SetCardAsync(link.Id, messageId, proposalId, ct);
            return true;
        });

    public Task<bool> TakeCardAsync(ChatThreadLink link, string proposalId, CancellationToken ct) =>
        InScopeAsync<ChatThreadLinkRepository, bool>(r => r.TakeCardAsync(link.Id, proposalId, ct));

    private async Task<T> InScopeAsync<TRepository, T>(Func<TRepository, Task<T>> op) where TRepository : notnull
    {
        using var scope = scopes.CreateScope();
        return await op(scope.ServiceProvider.GetRequiredService<TRepository>());
    }
}
