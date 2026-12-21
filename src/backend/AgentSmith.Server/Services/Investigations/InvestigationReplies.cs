using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Investigations;

/// <summary>2026-12-20-7534h: how an investigation comes back into its conversation.</summary>
public interface IInvestigationReplies
{
    /// <summary>A run that ended without a finding: its reason, kept and sent, and no turn.</summary>
    Task FailedAsync(SpecDialogSession session, string runId, string reason, CancellationToken ct);

    /// <summary>The finding, as a message of the poster who asked, which runs one turn.</summary>
    Task FindingAsync(SpecDialogSession session, string runId, string finding, InvestigationPoster poster, CancellationToken ct);
}

/// <summary>2026-12-20-7534h: the conversation's own notices and router — the reason as a notice, the finding routed as a
/// message, so the turn it runs is an ordinary turn of that conversation.</summary>
public sealed class ConversationInvestigationReplies(SpecDialogNotices notices, SpecDialogRouter router) : IInvestigationReplies
{
    public Task FailedAsync(SpecDialogSession session, string runId, string reason, CancellationToken ct) =>
        notices.SayAsync(SpecDialogSessionMapper.ToState(session), $"Investigation {runId} ended without a finding: {reason}", ct, runId);

    public async Task FindingAsync(SpecDialogSession session, string runId, string finding, InvestigationPoster poster, CancellationToken ct) =>
        await router.TryRouteAsync(finding, poster.Id, session.ChannelId, session.ThreadId, session.Platform, poster.MayStartRuns, ct,
            author: $"investigation {runId}");
}
