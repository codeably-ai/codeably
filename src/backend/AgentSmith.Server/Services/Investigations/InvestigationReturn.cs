using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Investigations;

/// <summary>
/// 2026-12-20-7534h: the chat-run follower's sub-pass that brings an investigation back. Every replica reads the
/// conversations whose investigate run ended; the one whose compare-and-set clears the slot returns it — a finding as a
/// message run as the poster who asked (the partner offers a bug ticket, the steward a fix spec), the conversation marked
/// for a person's review; a run that failed as its reason, with no turn. A conversation someone holds waits a pass.
/// </summary>
public sealed class InvestigationReturn(IServiceScopeFactory scopes, IRunOutcomeReader outcomes, ILogger<InvestigationReturn> logger)
{
    public async Task ReturnOnceAsync(CancellationToken ct)
    {
        List<SpecDialogSession> waiting;
        await using (var scope = scopes.CreateAsyncScope())
            waiting = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<SpecDialogSession>().AsNoTracking()
                .Where(s => s.InvestigationRunId != null).ToListAsync(ct);
        foreach (var session in waiting)
        {
            try { await ReturnAsync(session, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Returning investigation {RunId} to {Conversation} failed this pass", session.InvestigationRunId, session.SessionId);
            }
        }
    }

    private async Task ReturnAsync(SpecDialogSession session, CancellationToken ct)
    {
        var runId = session.InvestigationRunId!;
        if (await outcomes.ReadAsync(runId, ct) is not { IsEnded: true } outcome) return;
        if (!string.IsNullOrEmpty(session.HolderId)) return; // someone holds the conversation: the next pass
        var found = outcome.Status == RunStatuses.Success;
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var claimed = await services.GetRequiredService<IUnitOfWork>().Set<SpecDialogSession>()
            .Where(s => s.Id == session.Id && s.InvestigationRunId == runId)
            .ExecuteUpdateAsync(r => r.SetProperty(s => s.InvestigationRunId, (string?)null)
                .SetProperty(s => s.InvestigationPosterJson, (string?)null)
                .SetProperty(s => s.HumanReview, s => s.HumanReview || found), ct);
        if (claimed == 0) return; // another replica returned it
        var replies = services.GetRequiredService<IInvestigationReplies>();
        if (found) await replies.FindingAsync(session, runId, outcome.Summary ?? string.Empty, Poster(session), ct);
        else await replies.FailedAsync(session, runId, outcome.Summary ?? outcome.Status, ct);
    }

    private static InvestigationPoster Poster(SpecDialogSession session) =>
        (session.InvestigationPosterJson is { } json ? JsonSerializer.Deserialize<InvestigationPoster>(json) : null)
        ?? new InvestigationPoster(session.UserId, null, false);
}
