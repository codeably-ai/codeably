using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: pushes what changed in a PoC conversation's /work/poc since the last push — the whole folder to the
/// PoC's branch (<see cref="PocBuildBranchWrite"/>), then the changed and deleted files into the preview (PocPreviewSync;
/// an unsynced preview gets the whole folder of this turn instead), then the preview touched. The branch goes first so a
/// wake that reads the head after this push's diff landed pushes the turn's changes too (PocPreviewSyncHandler). The folder
/// is held to pocs.archive's bounds from the listing's sizes before a byte is read. Nothing changed pushes nothing. Every
/// failure is a sentence for the reply; the turn never fails on it, and a push that did not reach git keeps the old snapshot.
/// 2026-12-10-0bceb: a change is pushed only once <see cref="PocChangeCheck"/> is green (or cannot run: unchecked, logged);
/// a red check writes and syncs nothing, keeps the snapshot and answers with the check's output, so show_changes hands it
/// to the agent and the turn's end sends the master back once (PocBuildPublishChangesHandler).
/// </summary>
public sealed class PocBuildPublisher(
    PocBuildManifest manifest, PocBranchBytes bytes, PocPreviewSync sync, PocBuildBranchWrite branch, IPocPreviewStore previews,
    PocsConfigSource config, PocChangeCheck check, ILogger<PocBuildPublisher> logger)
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
            if (changed.Count == 0 && deleted.Count == 0)
            {
                turn.CheckRed = null;
                return "Nothing changed since the last push.";
            }
            if (Oversize(now, config.Current().Archive) is { } tooLarge)
            {
                turn.Say(tooLarge);
                return tooLarge;
            }
            if (await CheckAsync(turn, sandbox, pocId, ct) is { } red) return red;
            var files = await ReadAsync(sandbox, now, ct);
            var sha = await branch.WriteAsync(turn, poc, files, "chat change", ct);
            var paths = changed.Select(e => e.Path).ToHashSet(StringComparer.Ordinal);
            var synced = await sync.PushAsync(pocId, [.. files.Where(f => paths.Contains(f.Path))], deleted, files, ct);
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

    /// <summary>2026-12-10-0bceb: null when the change may be pushed; the refusal, with the check's output, when it is red.</summary>
    private async Task<string?> CheckAsync(PocBuildTurn turn, PocBuildSandbox sandbox, long pocId, CancellationToken ct)
    {
        var checkedNow = await check.RunAsync(sandbox.Sandbox, ct);
        if (checkedNow.Outcome == PocChangeCheckOutcome.Unchecked)
            logger.LogInformation("PoC {PocId} pushes {Said}", pocId, checkedNow.Said);
        if (checkedNow.Outcome != PocChangeCheckOutcome.Red)
        {
            turn.CheckRed = null;
            return null;
        }
        turn.CheckRed = checkedNow.Said;
        return "Not pushed: the check (npm run check, the type check of web and api) failed, so the preview keeps its last "
            + $"state. Fix this in {PocBuildPaths.Root}, then push again:\n{checkedNow.Said}";
    }

    /// <summary>Why the folder is not pushed, from the listing's sizes alone: more files or bytes than an upload may hold
    /// (pocs.archive.max_entries, max_unpacked_mb); null when it fits.</summary>
    public static string? Oversize(IReadOnlyList<PocBuildEntry> now, PocArchiveLimits limits)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(limits);
        if (now.Count > limits.MaxEntries)
            return $"Nothing was pushed: the folder holds {now.Count} files, more than {PocArchiveLimits.MaxEntriesKey} ({limits.MaxEntries}), "
                + "the bound every PoC folder is held to; remove files and push again.";
        var bytes = now.Sum(e => e.Size);
        var bound = limits.MaxUnpackedMb * 1024L * 1024L;
        return bytes > bound
            ? $"Nothing was pushed: the folder is {bytes} bytes, more than {PocArchiveLimits.MaxUnpackedMbKey} ({limits.MaxUnpackedMb} MB), "
                + "the bound every PoC folder is held to; remove files and push again."
            : null;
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
