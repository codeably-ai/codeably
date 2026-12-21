using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Specs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-21-5fc2: removes the ticket branch previews of the run's project whose ticket carries a close mark or whose
/// branch its repository's host no longer lists (<see cref="BranchPreviewRemoval"/>, one by one). A host that lists no
/// branches, or that failed to list them, leaves its previews to the close marks alone. The step fails only when every
/// removal it tried failed; a preview a run holds is kept for the next pass without failing it.
/// </summary>
public sealed class RemoveBranchPreviewsHandler(
    IPocPreviewStore previews, ITicketClosedMarkStore marks, ISourceProviderFactory sources, BranchPreviewRemoval removal,
    ILogger<RemoveBranchPreviewsHandler> logger) : ICommandHandler<RemoveBranchPreviewsContext>
{
    public async Task<CommandResult> ExecuteAsync(RemoveBranchPreviewsContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var rows = await previews.BranchesAsync(context.Project.Name, cancellationToken);
        if (rows.Count == 0) return CommandResult.Ok("No ticket preview in this project.");
        var due = await DueAsync(context.Project, rows, cancellationToken);
        if (due.Count == 0) return CommandResult.Ok($"No ticket preview to remove: {rows.Count} kept, their tickets open and branches there.");
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) && !string.IsNullOrEmpty(id) ? id : null;
        if (runId is null) return CommandResult.Fail("No ticket preview is removed: this run has no run id to take the preview gate with.");
        var outcomes = new List<BranchPreviewRemoved>();
        foreach (var (preview, why) in due) outcomes.Add(await removal.RemoveAsync(preview, runId, why, cancellationToken));
        var message = string.Join("; ", outcomes.Select(o => o.Line)) + ".";
        var failed = outcomes.Count(o => o.As == BranchPreviewRemovedAs.Failed);
        return failed > 0 && failed == outcomes.Count(o => o.As != BranchPreviewRemovedAs.Skipped) ? CommandResult.Fail(message) : CommandResult.Ok(message);
    }

    // Each preview whose ticket is closed or whose branch is gone, and which of the two.
    private async Task<List<(BranchPreview Preview, string Why)>> DueAsync(ResolvedProject project, IReadOnlyList<BranchPreview> rows, CancellationToken ct)
    {
        var closed = await ClosedAsync(project, rows, ct);
        var listed = new Dictionary<string, IReadOnlySet<string>?>(StringComparer.OrdinalIgnoreCase);
        var due = new List<(BranchPreview, string)>();
        foreach (var row in rows)
        {
            if (closed.Contains(row.Ticket)) { due.Add((row, "its ticket is closed")); continue; }
            if (!listed.TryGetValue(row.Repo, out var branches)) listed[row.Repo] = branches = await BranchesAsync(project, row.Repo, ct);
            if (branches is not null && !branches.Contains(row.Branch)) due.Add((row, $"its branch {row.Branch} is gone"));
        }
        return due;
    }

    // The tickets among the rows a person closed; their key is the one a close writes (TicketLandingRecorder.KeyOf).
    private async Task<HashSet<string>> ClosedAsync(ResolvedProject project, IReadOnlyList<BranchPreview> rows, CancellationToken ct)
    {
        var platform = project.Tracker.Type.ToString().ToLowerInvariant();
        var keys = rows.ToDictionary(r => TicketKey.For(platform, r.Ticket).Value, r => r.Ticket, StringComparer.OrdinalIgnoreCase);
        var closed = await marks.OfAsync(project.Tracker.Name, [.. keys.Keys], ct);
        return closed.Select(m => keys.GetValueOrDefault(m.TicketKey)).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    // The branches the repository's host lists; null when it lists none or could not say.
    private async Task<IReadOnlySet<string>?> BranchesAsync(ResolvedProject project, string repoName, CancellationToken ct)
    {
        if (project.Repos.FirstOrDefault(r => string.Equals(r.Name, repoName, StringComparison.OrdinalIgnoreCase)) is not { } repo) return null;
        if (sources.Create(repo) is not IWorkBranchCleanup host) return null;
        try
        {
            return (await host.ListWorkBranchesAsync(ct)).Select(tip => tip.Name).ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "{Repo}: its branches could not be listed; its ticket previews go by the close marks alone", repo.Name);
            return null;
        }
    }
}
