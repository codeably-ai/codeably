using System.Text.Json;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Contracts.Deployment;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Deployment;

/// <summary>
/// 2026-12-20-7534i: the deploy follow's proposal pass. A record whose watch ended is claimed once (WatchProposedAtTicks by
/// compare-and-set); for each spec its finding ties a new high or medium signature to — unless the watch of an earlier
/// environment of that version proposed it — the spec's approved series names the conversation, which gets a fix draft
/// keyed {watchRunId}:{specId}. Otherwise the finding stays on the run page and the record's note says why.
/// </summary>
public sealed class DeployWatchProposal(
    DeployWatchRepository records, IRunOutcomeReader outcomes, IDeployWatchDrafts drafts, TimeProvider clock)
{
    public async Task ProposeAsync(int cap, CancellationToken ct)
    {
        foreach (var listed in await records.WatchedUnproposedAsync(cap, ct))
        {
            var watch = listed.WatchRunId!;
            if (await outcomes.ReadAsync(watch, ct) is not { IsEnded: true } outcome) continue;
            if (!await records.ClaimProposalAsync(listed.RunId, clock.GetUtcNow().UtcTicks, ct)) continue;
            var record = await records.FindAsync(listed.RunId, ct) ?? listed;
            var finding = string.IsNullOrWhiteSpace(record.WatchFindingJson) ? null
                : JsonSerializer.Deserialize<DeployWatchFinding>(record.WatchFindingJson);
            var lines = finding is null ? [$"deploy watch {watch} ended without a finding: {outcome.Summary ?? outcome.Status}"]
                : await ProposeAllAsync(record, watch, finding, ct);
            if (lines.Count > 0) await records.SetNoteAsync(record.RunId, string.Join("; ", new[] { record.Note }.Concat(lines)
                .Where(l => !string.IsNullOrWhiteSpace(l))), ct);
        }
    }

    private async Task<List<string>> ProposeAllAsync(
        Infrastructure.Persistence.Entities.DeployRecord record, string watch, DeployWatchFinding finding, CancellationToken ct)
    {
        var lines = new List<string>();
        foreach (var group in finding.Proposable.GroupBy(s => s.Spec!, StringComparer.Ordinal))
        {
            var spec = group.Key;
            if (await records.ProposedEarlierAsync(record, spec, ct))
                lines.Add($"fix for {spec} not proposed again: an earlier environment's watch of {record.Version} proposed it");
            else if (await records.ApprovalOfAsync(spec, ct) is not { } approval)
                lines.Add($"fix for {spec} stays on run {watch}: no approved series of it names a conversation");
            else
            {
                var draft = DeployWatchFixDraft.Build(new SeriesIdFactory(clock).Mint(), spec, approval.TicketId, record.Version,
                    record.Environment, [.. group]);
                var refused = await drafts.ProposeAsync(approval.Conversation, $"{watch}:{spec}", draft, ct);
                lines.Add(refused is null ? $"fix for {spec} proposed in conversation {approval.Conversation}"
                    : $"fix for {spec} stays on run {watch}: {refused}");
            }
        }
        return lines;
    }
}
