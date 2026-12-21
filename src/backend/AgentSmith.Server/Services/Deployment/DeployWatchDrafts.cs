using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Investigations;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Deployment;

/// <summary>2026-12-20-7534i: puts a deploy watch's fix draft before the conversation its spec was approved in.</summary>
public interface IDeployWatchDrafts
{
    /// <summary>Null when the draft is stored and shown; otherwise why it was not.</summary>
    Task<string?> ProposeAsync(string conversation, string key, SpecOutcome draft, CancellationToken ct);
}

/// <summary>
/// 2026-12-20-7534i: stores the draft keyed {watchRunId}:{specId} and shows it as a turn's outcome is shown — on the page and
/// as a card in a linked thread — then marks the conversation, so its filing waits for a person (7534h). An awaiting
/// proposal is never replaced, and a closed conversation takes none.
/// </summary>
public sealed class ConversationDeployWatchDrafts(
    SpecDialogSessionRepository sessions, SpecDialogSessionManager manager, SpecDialogProposalState proposals,
    SpecDialogOutcomeFlow flow, ConversationReviewMark marks) : IDeployWatchDrafts
{
    public async Task<string?> ProposeAsync(string conversation, string key, SpecOutcome draft, CancellationToken ct)
    {
        if (await sessions.GetBySessionIdAsync(conversation, ct) is not { ThreadId: { } thread } session
            || await manager.GetOpenByThreadAsync(session.Platform, thread, ct) is not { } state)
            return $"conversation {conversation} is not open";
        if (await proposals.AwaitingIdAsync(state, ct) is not null) return $"a proposal already awaits a decision in conversation {conversation}";
        await flow.HandleAsync(state, draft, ct, runId: key);
        await marks.MarkAsync(conversation, ct);
        return null;
    }
}
