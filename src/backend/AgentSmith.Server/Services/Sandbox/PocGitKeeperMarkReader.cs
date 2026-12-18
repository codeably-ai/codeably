using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Sandbox;

/// <summary>
/// 2026-12-17-3524a: the reapers' keeper rail, read once per scan. A keeper-labelled sandbox is spared while its mark is
/// live, while the store cannot be read, and for one refresh period after its mark was first seen missing — a flushed
/// Redis loses every mark at once, and a working keeper writes its mark back within that period. A scan with no
/// keeper-labelled candidate reads nothing.
/// </summary>
public sealed class PocGitKeeperMarkReader(IPocGitKeeperMarks marks, TimeProvider clock, ILogger<PocGitKeeperMarkReader> logger)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, DateTimeOffset> _missingSince = new(StringComparer.Ordinal);

    public async Task<SparedKeepers> ReadAsync(IEnumerable<SandboxReapCandidate> candidates, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> keepers = [.. candidates.Where(c => c.IsPocGitKeeper && c.JobId.Length > 0)
            .Select(c => c.JobId).Distinct(StringComparer.Ordinal)];
        if (keepers.Count == 0) return SparedKeepers.None;
        try
        {
            return SparedKeepers.Of(Spared(keepers, await marks.LiveAsync(keepers, cancellationToken)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read the marks of {Count} kept PoC git sandbox(es) — sparing them this scan", keepers.Count);
            return SparedKeepers.Unanswered;
        }
    }

    private List<string> Spared(IReadOnlyCollection<string> keepers, IReadOnlySet<string> live)
    {
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            foreach (var gone in _missingSince.Keys.Where(jobId => !keepers.Contains(jobId)).ToList()) _missingSince.Remove(gone);
            foreach (var jobId in live) _missingSince.Remove(jobId);
            foreach (var jobId in keepers.Where(jobId => !live.Contains(jobId))) _missingSince.TryAdd(jobId, now);
            return [.. keepers.Where(jobId => live.Contains(jobId) || now - _missingSince[jobId] < IPocGitKeeperMarks.RefreshEvery)];
        }
    }
}
