using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: pushes what changed in a PoC conversation's /work/poc since the last push — the changed and deleted
/// files into the preview first (PocPreviewSync), so the preview never waits on git, then the whole folder to the PoC's
/// branch (<see cref="PocBuildBranchWrite"/>), then the preview touched. Nothing changed pushes nothing. Every failure is a
/// sentence for the reply; the turn never fails on it, and a push that did not reach git keeps the old snapshot.
/// </summary>
public sealed class PocBuildPublisher(
    PocBuildManifest manifest, PocBranchBytes bytes, PocPreviewSync sync, PocBuildBranchWrite branch, IPocPreviewStore previews,
    ILogger<PocBuildPublisher> logger)
{
    public async Task<string> PublishAsync(PocBuildTurn turn, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (turn.Sandbox is not { } sandbox) return turn.Refusal ?? "Nothing was pushed: this turn has no build sandbox.";
        if (turn.PocId is not { } pocId || await previews.ReadAsync(pocId, ct) is not { } poc)
            return "Nothing was pushed: there is no PoC yet; shape it with shape_poc first.";
        try
        {
            var now = await manifest.ReadAsync(sandbox.Sandbox, ct);
            var (changed, deleted) = Diff(turn.Snapshot, now);
            if (changed.Count == 0 && deleted.Count == 0) return "Nothing changed since the last push.";
            var synced = await sync.PushAsync(pocId, await ReadAsync(sandbox, changed, ct), deleted, ct);
            var sha = await branch.WriteAsync(turn, poc, await ReadAsync(sandbox, now, ct), "chat change", ct);
            await previews.TouchAsync(pocId, ct);
            turn.Snapshot = now;
            return $"{changed.Count} file(s) changed and {deleted.Count} deleted are commit {sha} on {poc.Branch}. {synced.Sentence}";
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or FormatException)
        {
            logger.LogWarning(ex, "Publishing the changes of PoC {PocId} failed", pocId);
            var said = $"The changes of '{poc.Name}' were not pushed: {ex.Message}. They stay in the sandbox for the next push.";
            turn.Say(said);
            return said;
        }
    }

    /// <summary>Changed: new, or another sha. Deleted: in the snapshot and gone.</summary>
    public static (IReadOnlyList<PocBuildEntry> Changed, IReadOnlyList<string> Deleted) Diff(
        IReadOnlyList<PocBuildEntry> snapshot, IReadOnlyList<PocBuildEntry> now)
    {
        var before = snapshot.ToDictionary(e => e.Path, e => e.Sha, StringComparer.Ordinal);
        var after = now.Select(e => e.Path).ToHashSet(StringComparer.Ordinal);
        return ([.. now.Where(e => !before.TryGetValue(e.Path, out var sha) || sha != e.Sha)],
            [.. snapshot.Select(e => e.Path).Where(p => !after.Contains(p))]);
    }

    private Task<IReadOnlyList<Contracts.Sandbox.ReferenceSetFile>> ReadAsync(
        PocBuildSandbox sandbox, IReadOnlyList<PocBuildEntry> entries, CancellationToken ct) =>
        bytes.ReadAsync(sandbox.Sandbox, PocBuildPaths.Root,
            [.. entries.Select(e => new PocBranchEntry("100644", e.Size, PocBuildPaths.Absolute(e.Path)))], ct);
}
