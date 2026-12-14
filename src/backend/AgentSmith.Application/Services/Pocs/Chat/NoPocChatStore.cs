using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a composition without a database holds no PoC conversation.</summary>
public sealed class NoPocChatStore : IPocChatStore
{
    public Task<long?> PocOfAsync(string conversationId, CancellationToken ct) => Task.FromResult<long?>(null);

    public Task<bool> BindAsync(string conversationId, long pocId, CancellationToken ct) => Task.FromResult(false);

    public Task<IReadOnlyList<string>> ConversationsAsync(long pocId, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task CloseAsync(long pocId, CancellationToken ct) => Task.CompletedTask;

    public Task<int> DeleteUploadsAsync(IReadOnlyCollection<string> conversationIds, CancellationToken ct) => Task.FromResult(0);

    public Task<bool> CloseUnshapedAsync(string conversationId, CancellationToken ct) => Task.FromResult(false);

    public Task<IReadOnlyList<string>> PreviewActiveAsync(IReadOnlyCollection<string> conversationIds, long sinceTicks, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<string>>([]);
}
