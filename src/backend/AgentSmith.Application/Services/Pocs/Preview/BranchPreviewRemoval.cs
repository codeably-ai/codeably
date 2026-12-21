using AgentSmith.Application.Services.Pocs.Removal;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-21-5fc2: one ticket branch preview removed, as a draft's preview is (<see cref="PocPreviewRemoval"/>) — the
/// preview gate taken for this run (a preview run under way keeps the row for the next pass), its GitOps file deleted when
/// codeably wrote it, so Argo CD prunes its namespace, its values in SecretScope.Preview deleted, and its row deleted last
/// (decision row_last), so a pass that fails part-way is retried from the row.
/// </summary>
public sealed class BranchPreviewRemoval(
    IPocPreviewStore store, PocPreviewRemoval files, PocSecretRemoval secrets, PocsConfigSource config, ILogger<BranchPreviewRemoval> logger)
{
    public async Task<BranchPreviewRemoved> RemoveAsync(BranchPreview preview, string runId, string why, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preview);
        var name = $"the preview of ticket {preview.Ticket} ({why})";
        if (await store.ClaimForRunAsync(preview.Id, runId, Lifecycle.ActiveRunReaper.LeaseFreshFor, ct) is { } held)
            return new(BranchPreviewRemovedAs.Skipped, $"{name} is kept for the next pass: its preview run {held} is under way");
        try
        {
            return await RemoveClaimedAsync(preview, name, runId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The preview of ticket {Ticket} was not removed", preview.Ticket);
            return new(BranchPreviewRemovedAs.Failed, $"{name} is not removed: {ex.Message}");
        }
    }

    private async Task<BranchPreviewRemoved> RemoveClaimedAsync(BranchPreview preview, string name, string runId, CancellationToken ct)
    {
        if (config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, preview.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return new(BranchPreviewRemovedAs.Failed, $"{name} is not removed: its target '{preview.Target}' is no longer in pocs.targets");
        var (sha, problem) = await files.DeleteFileAsync(target, preview.Key, $"preview {preview.Key}: ticket {preview.Ticket} preview removed", ct);
        if (problem is not null) return new(BranchPreviewRemovedAs.Failed, $"{name} is not removed: {problem}");
        var (_, refused) = await secrets.DeletePreviewAsync(preview.Id, runId, ct);
        if (refused is not null) return new(BranchPreviewRemovedAs.Failed, $"{name} is not removed: {refused}");
        await store.DeleteAsync(preview.Id, ct);
        return new(BranchPreviewRemovedAs.Removed, sha is null ? $"{name} is removed (no preview file)" : $"{name} is removed in commit {sha}");
    }
}
