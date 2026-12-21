using AgentSmith.Contracts.Reviews;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534i: the deploy watch's side of the deploy records. Each start and each proposal pass is claimed by a
/// compare-and-set (WatchRunId from null, WatchProposedAtTicks from null), so of two leaders one acts.
/// </summary>
public sealed partial class DeployWatchRepository(IUnitOfWork unitOfWork)
{
    private IQueryable<DeployRecord> Records => unitOfWork.Set<DeployRecord>();

    /// <summary>Settled records the follow has not decided a watch for, oldest settle first.</summary>
    public async Task<IReadOnlyList<DeployRecord>> UndecidedAsync(int cap, CancellationToken ct) =>
        await Records.AsNoTracking().Where(r => r.SettledAtTicks != null && r.WatchRunId == null)
            .OrderBy(r => r.SettledAtTicks).Take(cap).ToListAsync(ct);

    /// <summary>Records whose watch started and whose finding nobody claimed for proposals yet.</summary>
    public async Task<IReadOnlyList<DeployRecord>> WatchedUnproposedAsync(int cap, CancellationToken ct) =>
        await Records.AsNoTracking().Where(r => r.WatchRunId != null && r.WatchRunId != "" && r.WatchProposedAtTicks == null)
            .OrderBy(r => r.SettledAtTicks).Take(cap).ToListAsync(ct);

    public Task<bool> AnyPendingAsync(CancellationToken ct) => Records.AnyAsync(r => (r.SettledAtTicks != null && r.WatchRunId == null)
        || (r.WatchRunId != null && r.WatchRunId != "" && r.WatchProposedAtTicks == null), ct);

    /// <summary>Decides the record's watch — a run id, or empty for none — only if undecided; the note replaces the record's.</summary>
    public async Task<bool> DecideAsync(string recordRunId, string watch, string? note, CancellationToken ct) =>
        await Records.Where(r => r.RunId == recordRunId && r.WatchRunId == null)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.WatchRunId, watch).SetProperty(r => r.Note, note), ct) == 1;

    /// <summary>Gives a claimed start back, so the next pass tries again.</summary>
    public Task ReleaseAsync(string recordRunId, string watch, string? note, CancellationToken ct) =>
        Records.Where(r => r.RunId == recordRunId && r.WatchRunId == watch)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.WatchRunId, (string?)null).SetProperty(r => r.Note, note), ct);

    public async Task<bool> ClaimProposalAsync(string recordRunId, long at, CancellationToken ct) =>
        await Records.Where(r => r.RunId == recordRunId && r.WatchProposedAtTicks == null)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.WatchProposedAtTicks, at), ct) == 1;

    public Task<DeployRecord?> FindAsync(string recordRunId, CancellationToken ct) =>
        Records.AsNoTracking().FirstOrDefaultAsync(r => r.RunId == recordRunId, ct);

    public Task SetNoteAsync(string recordRunId, string? note, CancellationToken ct) =>
        Records.Where(r => r.RunId == recordRunId).ExecuteUpdateAsync(u => u.SetProperty(r => r.Note, note), ct);

    public Task SaveFindingAsync(string recordRunId, string json, CancellationToken ct) =>
        Records.Where(r => r.RunId == recordRunId).ExecuteUpdateAsync(u => u.SetProperty(r => r.WatchFindingJson, json), ct);

    /// <summary>The version the last green deploy of the same project, context and environment shipped before this one.</summary>
    public Task<string?> PreviousGreenVersionAsync(DeployRecord record, CancellationToken ct) =>
        Records.AsNoTracking().Where(r => r.Project == record.Project && r.Context == record.Context
                && r.Environment == record.Environment && r.DeliveredAtTicks < record.DeliveredAtTicks && r.SettledAtTicks != null
                && ((r.PipelineRunId != null && r.CiState == CiStates.Green)
                    || (r.PipelineRunId == null && r.PullRequestState == PrReviewStates.Merged && (r.CiState == CiStates.Green || r.CiState == CiStates.None))))
            .OrderByDescending(r => r.DeliveredAtTicks).Select(r => r.Version).FirstOrDefaultAsync(ct);

    /// <summary>Whether the watch of an earlier deploy of the same version to another environment proposed a fix for the spec.</summary>
    public async Task<bool> ProposedEarlierAsync(DeployRecord record, string specId, CancellationToken ct)
    {
        var keys = (await Records.AsNoTracking().Where(r => r.Project == record.Project && r.Context == record.Context
                && r.Version == record.Version && r.RunId != record.RunId && r.DeliveredAtTicks <= record.DeliveredAtTicks
                && r.WatchRunId != null && r.WatchRunId != "").Select(r => r.WatchRunId!).ToListAsync(ct))
            .Select(w => $"{w}:{specId}").ToList();
        return keys.Count > 0 && await unitOfWork.Set<SpecDialogProposal>().AnyAsync(p => keys.Contains(p.RunId), ct);
    }

    /// <summary>The conversation the spec's series was approved in and its ticket — the newest approval of the series whose base
    /// is the spec's id, or the spec's id less its series letter; null when none names a conversation.</summary>
    public async Task<(string Conversation, string TicketId)?> ApprovalOfAsync(string specId, CancellationToken ct)
    {
        var series = new[] { specId, SeriesBaseOf(specId) };
        var row = (await unitOfWork.Set<ApprovedSeries>().AsNoTracking() // ordered here: SQLite orders no DateTimeOffset
                .Where(a => series.Contains(a.SeriesId) && a.ApprovedInConversation != "")
                .Select(a => new { a.ApprovedAt, a.ApprovedInConversation, a.TicketId }).ToListAsync(ct))
            .OrderByDescending(a => a.ApprovedAt).FirstOrDefault();
        return row is null ? null : (row.ApprovedInConversation, row.TicketId);
    }

    /// <summary>A series member's base: the id less its series letter (<c>2026-08-24-8a3fa</c>, <c>p0057a</c>); any other id is
    /// its own.</summary>
    public static string SeriesBaseOf(string specId) => SeriesMember().IsMatch(specId) ? specId[..^1] : specId;

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2}-[0-9a-f]{4}|p\d{4,6})[a-z]$")]
    private static partial Regex SeriesMember();
}
