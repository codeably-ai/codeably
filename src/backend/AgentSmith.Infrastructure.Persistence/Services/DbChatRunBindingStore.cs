using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// IChatRunBindingStore facade for singleton callers (the chat-run follower on every replica).
/// Opens a scope per operation and delegates to the scoped repository.
/// </summary>
public sealed class DbChatRunBindingStore(IServiceScopeFactory scopeFactory) : IChatRunBindingStore
{
    public Task<bool> TryBindAsync(ChatRunBindingFact binding, CancellationToken cancellationToken) =>
        InScope(r => r.TryBindAsync(binding, cancellationToken));

    public Task<IReadOnlyList<ChatRunBindingFact>> ListOpenAsync(CancellationToken cancellationToken) =>
        InScope(r => r.ListOpenAsync(cancellationToken));

    public Task<IReadOnlyList<ChatRunCandidate>> ListUnboundRunsAsync(
        IReadOnlyCollection<string> projects, IReadOnlyCollection<string> ticketIds, CancellationToken cancellationToken) =>
        InScope(r => r.ListUnboundRunsAsync(projects, ticketIds, cancellationToken));

    public Task<bool> TryRecordQuestionAsync(
        string runId, string questionId, string? answerableJson, CancellationToken cancellationToken) =>
        InScope(r => r.TryRecordQuestionAsync(runId, questionId, answerableJson, cancellationToken));

    public Task<bool> TryCloseAsync(string runId, CancellationToken cancellationToken) =>
        InScope(r => r.TryCloseAsync(runId, cancellationToken));

    private async Task<T> InScope<T>(Func<ChatRunBindingRepository, Task<T>> operation)
    {
        using var scope = scopeFactory.CreateScope();
        return await operation(scope.ServiceProvider.GetRequiredService<ChatRunBindingRepository>());
    }
}
