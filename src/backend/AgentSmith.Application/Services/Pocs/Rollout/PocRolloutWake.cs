using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Providers;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-12-17-3524b: when one rollout follow reads next — at an Argo CD event of its Application or at the poll
/// interval, whichever comes first. The watch only wakes the follow; the verdict still comes from the follow's reads.
/// Events queued while the follow reads are drained before its next read, and once before its first wait (Argo CD sends
/// the Application's current state as soon as the watch opens). A watch that ends after an event or fails transiently is
/// reopened at most once per poll interval; one that is refused, or ends without a single event (a 404, an error line),
/// is not, and the follow polls on as before. No watch failure leaves this type. Built per follow, never resolved.
/// </summary>
public sealed class PocRolloutWake(
    IArgoCdClient argo, string application, TimeSpan poll, TimeProvider clock, ILogger logger, CancellationToken ct) : IAsyncDisposable
{
    private readonly CancellationTokenSource _watching = CancellationTokenSource.CreateLinkedTokenSource(ct);
    private IAsyncEnumerator<ArgoApplicationState>? _watch;
    private Task<bool>? _pending;
    private DateTimeOffset _opened;
    private int _events;
    private bool _stopped;
    private bool _waited;

    public void Start() => Open();

    public async Task DrainAsync()
    {
        while (_pending is { IsCompleted: true }) await SettleAsync();
    }

    /// <summary>Waits for the earlier of the next event and the poll interval; only the poll's delay is cancelled, the
    /// pending move of the watch carries over to the next wait.</summary>
    public async Task WaitAsync()
    {
        if (!_waited) await DrainAsync();
        _waited = true;
        if (!_stopped && _pending is null && _watch is null && clock.GetUtcNow() - _opened >= poll) Open();
        using var delaying = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var delay = Task.Delay(poll, clock, delaying.Token);
        while (_pending is { } move && await Task.WhenAny(delay, move) == move)
        {
            if (!await SettleAsync()) continue;
            await delaying.CancelAsync();
            return;
        }
        await delay;
    }

    public async ValueTask DisposeAsync()
    {
        await _watching.CancelAsync();
        if (_pending is { } move)
        {
            try { await move; }
            catch (OperationCanceledException ex) { logger.LogDebug(ex, "The Argo CD watch of {Application} closed", application); }
            catch (Exception ex) { logger.LogInformation(ex, "The Argo CD watch of {Application} failed while closing", application); }
        }
        _pending = null;
        await CloseAsync();
        _watching.Dispose();
    }

    private void Open()
    {
        _opened = clock.GetUtcNow();
        _events = 0;
        try
        {
            _watch = argo.WatchApplicationAsync(application, _watching.Token).GetAsyncEnumerator(_watching.Token);
            _pending = Move(_watch);
        }
        catch (Exception ex)
        {
            _pending = Task.FromException<bool>(ex);
        }
    }

    private static Task<bool> Move(IAsyncEnumerator<ArgoApplicationState> watch)
    {
        try { return watch.MoveNextAsync().AsTask(); }
        catch (Exception ex) { return Task.FromException<bool>(ex); }
    }

    /// <summary>Takes the completed move: true for an event (the next move is pending), false when the watch ended.</summary>
    private async Task<bool> SettleAsync()
    {
        var move = _pending!;
        _pending = null;
        if (move.IsCompletedSuccessfully && move.Result && _watch is { } watch)
        {
            _events++;
            _pending = Move(watch);
            return true;
        }
        Ended(move);
        await CloseAsync();
        return false;
    }

    private void Ended(Task<bool> move)
    {
        var failure = move.Exception?.GetBaseException();
        _stopped = failure is ArgoCdException { IsTransient: false } || (failure is null && !move.IsCanceled && _events == 0)
            || failure is not null and not ArgoCdException and not OperationCanceledException;
        if (_stopped) logger.LogInformation(failure, "The Argo CD watch of {Application} ended for good; the follow polls", application);
        else logger.LogInformation(failure, "The Argo CD watch of {Application} ended; it reopens at the next poll", application);
    }

    private async Task CloseAsync()
    {
        if (_watch is not { } watch) return;
        _watch = null;
        try { await watch.DisposeAsync(); }
        catch (Exception ex) { logger.LogDebug(ex, "The Argo CD watch of {Application} did not close cleanly", application); }
    }
}
