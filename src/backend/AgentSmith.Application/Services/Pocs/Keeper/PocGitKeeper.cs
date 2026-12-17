using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: keeps ONE PoC git sandbox per server, shared by every PoC and person (git credentials travel per
/// command, never in the pod). Take-or-create runs behind one gate: the first concurrent lease takes the pod back from the
/// held-sandbox register (or spawns one when none is held), the leases in between share it, and the last one holds it back
/// — so a capacity eviction can remove it only while nothing uses it. Idle past the keep, or when the host stops, it is
/// removed without the shutdown grace. A backend whose sandbox cannot be held gets that sandbox back unshared.
/// </summary>
public sealed class PocGitKeeper(IHeldSandboxRegister register, PocGitKeeperPods pods, TimeProvider clock, ILogger<PocGitKeeper> logger)
    : IAsyncDisposable, IDisposable
{
    public const string HoldKey = "poc-git";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _stopping = new();
    private IHoldableSandbox? _pod;
    private string? _jobId;
    private int _leases;
    private long _generation;
    private bool _broken;

    /// <summary>A lease on the kept sandbox, in a folder of its own; or, on a backend that cannot hold, a sandbox of its own.</summary>
    public async Task<ISandbox> LeaseAsync(TimeSpan keep, CancellationToken ct)
    {
        IHoldableSandbox pod;
        await _gate.WaitAsync(ct);
        try
        {
            if (_pod is null)
            {
                var opened = await TakeOrCreateAsync(keep, ct);
                if (opened is not IHoldableSandbox holdable) return opened;
                (_pod, _broken) = (holdable, false);
            }
            (pod, _leases, _generation) = (_pod, _leases + 1, _generation + 1);
        }
        finally { _gate.Release(); }
        var lease = new PocGitLease(pod, healthy => ReleaseAsync(healthy, keep), logger);
        await lease.OpenAsync(ct);
        return lease;
    }

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        await _gate.WaitAsync();
        try
        {
            if (_pod is { } pod) await pods.RemoveAsync(pod, "the server stops");
            else await RemoveHeldAsync("the server stops");
            (_pod, _jobId) = (null, null);
        }
        finally { _gate.Release(); }
    }

    /// <summary>A synchronous disposal stops the idle timers only; the kept sandbox is left to the reapers once its mark lapses.</summary>
    public void Dispose() => _stopping.Cancel();

    private async Task<ISandbox> TakeOrCreateAsync(TimeSpan keep, CancellationToken ct)
    {
        if (await register.TakeAsync(HoldKey, ct) is { } taken) return taken;
        if (_jobId is { } lost) await pods.ForgetAsync(lost); // evicted, or its agent gone: the register removed it
        var created = await pods.CreateAsync(keep, ct);
        _jobId = created is IHoldableSandbox ? created.JobId : null;
        return created;
    }

    private async ValueTask ReleaseAsync(bool healthy, TimeSpan keep)
    {
        await _gate.WaitAsync();
        try
        {
            _broken |= !healthy;
            if (--_leases > 0 || _pod is not { } pod) return;
            _pod = null;
            if (_broken || _stopping.IsCancellationRequested)
            {
                _jobId = null;
                await pods.RemoveAsync(pod, _broken ? "a lease could not clean up after itself" : "the server stops");
                return;
            }
            register.Hold(new HeldSandbox(HoldKey, string.Empty, pod));
            _ = ExpireAsync(_generation, keep);
        }
        finally { _gate.Release(); }
    }

    private async Task ExpireAsync(long generation, TimeSpan keep)
    {
        try { await Task.Delay(keep, clock, _stopping.Token); }
        catch (OperationCanceledException) { return; }
        await _gate.WaitAsync();
        try
        {
            if (generation == _generation && _pod is null) await RemoveHeldAsync($"idle for {(int)keep.TotalSeconds}s");
        }
        finally { _gate.Release(); }
    }

    // The register verifies the heartbeat on a take and removes a dead pod itself; an evicted one is already gone.
    private async Task RemoveHeldAsync(string why)
    {
        if (await register.TakeAsync(HoldKey, CancellationToken.None) is { } held) await pods.RemoveAsync(held, why);
        else if (_jobId is { } lost) await pods.ForgetAsync(lost);
        _jobId = null;
    }
}
