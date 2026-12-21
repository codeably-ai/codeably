using AgentSmith.Application.Services.Filing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Acts;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-11-17-5701b: files an approved proposal through a 'file' run — the server accepts the approval and starts the
/// run; the run's steps create, record, write and start, under a run id. It runs on no token: the approval is already
/// claimed, and a filing a caller's cancellation broke off would leave a created root nobody starts. The answer is the
/// run's report, or — when the run ended before it filed anything — a report carrying the run's failure.
/// 2026-11-17-e061a: launched through <see cref="IActRun"/>, the entry every act's run shares.
/// </summary>
/// 2026-12-20-7534h: a marked conversation's filing carries the mark to its tickets and clears it once something was filed.
public sealed class FilingRun(IActRun runs, Investigations.ConversationReviewMark? marks = null) : IFilingRun
{
    public async Task<FilingReport> RunAsync(
        ConversationState state, OutcomeProposal proposal, bool mayStartRuns, string? proposalId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        var project = state.Scope?.Project ?? state.Project;
        if (string.IsNullOrWhiteSpace(project))
            return new FilingReport([], "The conversation has no active-scope project to file tickets into.");
        var report = await RunRequestAsync(project, ConversationApproval.Request(state, proposal, mayStartRuns, proposalId));
        if (state.HumanReview && marks is not null && report.Filed.Count > 0) await marks.ClearAsync(state.JobId, CancellationToken.None);
        return report;
    }

    public async Task<FilingReport> RunRequestAsync(string project, FilingRequest request, string? seriesRunId = null)
    {
        var slot = new FilingReportSlot();
        var seeds = new Dictionary<string, object> { [ContextKeys.FilingRequest] = request, [ContextKeys.FilingReport] = slot };
        if (!string.IsNullOrEmpty(seriesRunId)) seeds[ContextKeys.SeriesRunId] = seriesRunId; // 2026-11-25-9992f: joins it
        var result = await runs.RunAsync(project, PipelinePresets.FileName, seeds);
        return slot.Report ?? new FilingReport([], result.Message ?? "The filing run ended before it filed anything.");
    }
}
