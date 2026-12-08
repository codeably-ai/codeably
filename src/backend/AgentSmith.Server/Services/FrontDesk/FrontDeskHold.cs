using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: one turn's hold on a thread across replicas. Taking it waits while another turn holds the thread;
/// once held, the claim is renewed in the background until the hold is released or disposed, so a turn that runs
/// long keeps it and one whose replica died loses it a lease later.
/// </summary>
internal sealed class FrontDeskHold : IAsyncDisposable
{
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(90); // not a limit: how long a dead replica's claim outlives it
    private static readonly TimeSpan Renewal = TimeSpan.FromSeconds(30); // not a limit: the renewal cadence, a third of the lease
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1); // not a limit: how often a waiting message looks again

    private readonly FrontDeskThreads _threads;
    private readonly ChatThread _thread;
    private readonly ILogger _logger;
    private readonly string _token = Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _renewing = new();
    private Task _renewal = Task.CompletedTask;
    private bool _released;

    private FrontDeskHold(FrontDeskThreads threads, ChatThread thread, ILogger logger) =>
        (_threads, _thread, _logger) = (threads, thread, logger);

    /// <summary>Waits until the thread is free, then holds it.</summary>
    public static async Task<FrontDeskHold> TakeAsync(FrontDeskThreads threads, ChatThread thread, TimeProvider clock, ILogger logger, CancellationToken ct)
    {
        var hold = new FrontDeskHold(threads, thread, logger);
        while (!await threads.TryClaimAsync(thread, hold._token, Lease, ct))
            await Task.Delay(Poll, clock, ct);
        hold._renewal = hold.RenewAsync(clock);
        return hold;
    }

    /// <summary>Stores the exchange and frees the thread.</summary>
    public async Task ReleaseAsync(IEnumerable<AgentSmith.Contracts.Models.FrontDeskLine> lines, int maxChars, CancellationToken ct)
    {
        await StopAsync();
        _released = true;
        if (!await _threads.ReleaseAsync(_thread, _token, lines, maxChars, ct))
            _logger.LogWarning("The front desk's claim on thread {Thread} lapsed; this exchange was not kept", _thread.ThreadId);
    }

    /// <summary>Drops the thread's row: it shows a conversation now, so the desk keeps nothing of it.</summary>
    public async Task DropAsync(CancellationToken ct)
    {
        await StopAsync();
        _released = true;
        await _threads.DropAsync(_thread, _token, ct);
    }

    // A turn that ended without releasing (it threw) frees the thread and keeps the exchange as it was; a failure here is
    // logged, never thrown over the turn's own.
    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        try
        {
            if (!_released)
                await _threads.ReleaseAsync(_thread, _token, await _threads.EarlierAsync(_thread, CancellationToken.None), int.MaxValue, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The front desk could not free thread {Thread}; its claim lapses on its own", _thread.ThreadId);
        }
        _renewing.Dispose();
    }

    private async Task StopAsync()
    {
        if (!_renewing.IsCancellationRequested) await _renewing.CancelAsync();
        await _renewal;
    }

    // Runs until the hold ends; a renewal that fails is logged and tried again at the next beat.
    private async Task RenewAsync(TimeProvider clock)
    {
        while (!_renewing.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Renewal, clock, _renewing.Token);
                if (!await _threads.RenewAsync(_thread, _token, Lease, _renewing.Token))
                    _logger.LogWarning("The front desk lost its claim on thread {Thread}", _thread.ThreadId);
            }
            catch (OperationCanceledException) when (_renewing.IsCancellationRequested)
            {
                // released
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The front desk could not renew its claim on thread {Thread}", _thread.ThreadId);
            }
        }
    }
}
