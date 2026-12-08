using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: the front-desk rows of chat threads, each operation in a scope of its own — a turn's claim is
/// renewed beside the run, which has a unit of work of its own.
/// </summary>
internal sealed class FrontDeskThreads(IServiceScopeFactory scopes, TimeProvider clock)
{
    public Task<bool> TryClaimAsync(ChatThread thread, string token, TimeSpan lease, CancellationToken ct) =>
        InScopeAsync(r => r.TryClaimAsync(thread.Platform, thread.ThreadId!, token, Until(lease), clock.GetUtcNow(), ct));

    public Task<bool> RenewAsync(ChatThread thread, string token, TimeSpan lease, CancellationToken ct) =>
        InScopeAsync(r => r.RenewAsync(thread.Platform, thread.ThreadId!, token, Until(lease), ct));

    public async Task<IReadOnlyList<FrontDeskLine>> EarlierAsync(ChatThread thread, CancellationToken ct) =>
        FrontDeskHistory.Read(await InScopeAsync(r => r.TranscriptAsync(thread.Platform, thread.ThreadId!, ct)));

    /// <summary>Stores the exchange, newest kept within <paramref name="maxChars"/>, and frees the thread; false when the
    /// claim had lapsed to another turn, which then keeps its own.</summary>
    public Task<bool> ReleaseAsync(ChatThread thread, string token, IEnumerable<FrontDeskLine> lines, int maxChars, CancellationToken ct) =>
        InScopeAsync(r => r.ReleaseAsync(thread.Platform, thread.ThreadId!, token, FrontDeskHistory.Write(lines, maxChars), clock.GetUtcNow(), ct));

    /// <summary>Drops the thread's exchange, claim and all, while this token holds it: the thread shows a conversation now.</summary>
    public Task DropAsync(ChatThread thread, string token, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            await r.DeleteAsync(thread.Platform, thread.ThreadId!, token, ct);
            return true;
        });

    private long Until(TimeSpan lease) => (clock.GetUtcNow() + lease).UtcTicks;

    private async Task<T> InScopeAsync<T>(Func<FrontDeskThreadRepository, Task<T>> op)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await op(scope.ServiceProvider.GetRequiredService<FrontDeskThreadRepository>());
    }
}
