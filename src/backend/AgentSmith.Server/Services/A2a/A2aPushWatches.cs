using AgentSmith.Server.A2a;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.A2a;

/// <summary>
/// 2026-12-15-4d80c: the push watches this replica runs, one per task and registrant. A start while that watch follows
/// the turn joins it and moves it to the newest send's mark (<see cref="A2aPushWatchLease"/>); the watch reads the
/// webhooks anew on every poll, so a webhook registered meanwhile is posted to as well. A watch that starts after another
/// on the same slot let go waits for that one's settled POSTs first. A watch runs on a fresh async scope, nobody awaits
/// it, and its task is handed to <see cref="IDispatchedWork"/> where one is registered. It ends with the replica: what it
/// had not posted yet is not posted. It lives beside the targets rather than in Server/A2a because it resolves the watch
/// from a scope it opens.
/// </summary>
internal sealed class A2aPushWatches(IServiceScopeFactory scopes, ILogger<A2aPushWatches> logger, IDispatchedWork? observed = null)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, A2aPushWatchLease> _running = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Task> _last = new(StringComparer.Ordinal);

    /// <summary>Starts the task's watch; false when one runs already and this start joined it.</summary>
    public bool Start(A2aPushWatchStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        Task work;
        lock (_gate)
        {
            if (_running.TryGetValue(start.Key, out var running) && running.Join(start.Mark)) return false;
            A2aPushWatchLease? lease = null;
            lease = new A2aPushWatchLease(_gate, start.Mark, _last.GetValueOrDefault(start.Key) ?? Task.CompletedTask,
                () => Forget(_running, start.Key, lease!));
            _running[start.Key] = lease;
            using (ExecutionContext.SuppressFlow()) work = Task.Run(() => RunAsync(start, lease), CancellationToken.None);
            _last[start.Key] = work;
            work.ContinueWith(_ => { lock (_gate) Forget(_last, start.Key, work); }, TaskScheduler.Default);
        }
        observed?.Started(work);
        return true;
    }

    private async Task RunAsync(A2aPushWatchStart start, A2aPushWatchLease lease)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<A2aPushWatch>().RunAsync(start, lease, CancellationToken.None);
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "The A2A push watch on task {Task} failed", start.Task);
        }
        finally
        {
            lease.Release();
        }
    }

    // Removes the entry only while it is still this one: a newer watch on the same key keeps its own.
    private static void Forget<T>(Dictionary<string, T> entries, string key, T entry) where T : class
    {
        if (entries.TryGetValue(key, out var current) && ReferenceEquals(current, entry)) entries.Remove(key);
    }
}
