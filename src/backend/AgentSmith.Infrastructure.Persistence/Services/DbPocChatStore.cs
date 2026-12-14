using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-07-77d3f: IPocChatStore, a scope per operation over the scoped repository — the DbPocPreviewStore
/// pattern.</summary>
public sealed class DbPocChatStore(IServiceScopeFactory scopeFactory) : IPocChatStore
{
    public Task<long?> PocOfAsync(string conversationId, CancellationToken ct) => With(r => r.PocOfAsync(conversationId, ct));

    public Task<bool> BindAsync(string conversationId, long pocId, CancellationToken ct) =>
        With(r => r.BindAsync(conversationId, pocId, ct));

    public Task<IReadOnlyList<string>> ConversationsAsync(long pocId, CancellationToken ct) => With(r => r.SessionsOfAsync(pocId, ct));

    public Task CloseAsync(long pocId, CancellationToken ct) => With(r => r.CloseOfPocAsync(pocId, ct));

    public Task<int> DeleteUploadsAsync(IReadOnlyCollection<string> conversationIds, CancellationToken ct) =>
        With(r => r.DeleteUploadsAsync(conversationIds, ct)); // 2026-12-14-666cm

    public Task<bool> CloseUnshapedAsync(string conversationId, CancellationToken ct) => With(r => r.CloseUnshapedAsync(conversationId, ct));

    public Task<IReadOnlyList<string>> PreviewActiveAsync(IReadOnlyCollection<string> conversationIds, long sinceTicks, CancellationToken ct) =>
        With(r => r.PreviewActiveAsync(conversationIds, sinceTicks, ct));

    private async Task<T> With<T>(Func<PocChatSessionRepository, Task<T>> work)
    {
        using var scope = scopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<PocChatSessionRepository>());
    }
}
