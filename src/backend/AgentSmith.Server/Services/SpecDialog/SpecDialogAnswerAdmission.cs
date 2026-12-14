using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-09-17-042el: a thread message after it is stored. <paramref name="Answered"/> says it went
/// to the question a running turn is blocked on; otherwise it is a message for the turn gate.
/// 2026-11-10-ccd9: <paramref name="Decision"/> is the approve or reject word it carries, recorded
/// tentatively until the decision path says whether it decided a card.
/// </summary>
public sealed record SpecDialogAdmitted(ConversationState State, bool Answered, SpecDialogDecision? Decision = null);

/// <summary>
/// 2026-09-17-042el: stores a thread message and, when a turn is blocked on a question, hands it
/// over as the answer.
/// <para>
/// The gate is not touched: a question is pending only while a turn holds it. The question is
/// peeked before the append and taken after it, so an append that throws leaves it answerable.
/// 2026-11-10-ccd9: an approval is no longer a pending question. A message that is an approve or
/// reject word is stored WITH that decision before the gate, and <see cref="UndecideAsync"/> takes the
/// decision back when it decided no card — so a message is never lost to a busy gate.
/// </para>
/// </summary>
public sealed class SpecDialogAnswerAdmission(
    SpecDialogSessionManager sessions,
    SpecDialogPendingQuestions pendingQuestions,
    IDialogueTransport dialogueTransport,
    SpecDialogProposalState? proposals = null, // 2026-11-11-205fe
    Tickets.Text.TicketTextEditAnswers? edits = null, // 2026-11-23-31dcg: a person's turn answers the text edits put to it
    Contracts.IChatThreadMirror? mirror = null, // 2026-12-06-d153b: a person's message reaches a chat thread showing it
    DialogDeciderGrants? grants = null, // 2026-12-07-8c7f: whether chat's own call vouched for the source
    Application.Services.Pocs.Variables.PocVariableAnswer? pocVariables = null) // 2026-12-14-666cd
{
    /// <summary>The stored message and whether it answered; null when the thread has no open session.
    /// 2026-12-06-d153b: <paramref name="source"/> is where it was written from, kept on the turn.
    /// The author is the poster's display name, recorded on the stored turn. 2026-11-11-205fe: a decided turn names the
    /// proposal it decides — the card it was sent from, else the one awaiting — so a crash before the decision path
    /// ran leaves a decision the view reads as not applied while that proposal still awaits.</summary>
    public async Task<SpecDialogAdmitted?> AdmitAsync(
        string text, string userId, string platform, string threadId, CancellationToken ct,
        string? author = null, string? proposalId = null, string? source = null)
    {
        var open = await sessions.GetOpenByThreadAsync(platform, threadId, ct);
        if (open is null) return null;
        var asked = pendingQuestions.TryPeek(open.JobId, out var peeked) ? peeked : null;
        // 2026-12-14-666cd: a PoC variable question is answered by its fixed text only — the typed one is never stored;
        // without the value nothing is stored at all (the routes refused it first; this is the race after them).
        if (asked is { Question.PocVariable: not null })
        {
            if (await FixedTextAsync(open, asked, ct) is not { } fixedText) return null;
            text = fixedText;
        }
        var decision = asked is null ? SpecDialogAnswerWords.DecisionIn(text) : SpecDialogAnswerWords.DecisionOn(asked.Question, text);
        var named = decision is null || asked is not null ? null // an answer to a live question names no proposal
            : proposalId ?? (proposals is null ? null : await proposals.AwaitingIdAsync(open, ct));
        var state = await sessions.AppendTurnAsync(
            platform, threadId, TranscriptRole.User, text, null, decision, ct, author, decisionProposalId: named, source: source);
        if (state is null) return null;
        if (mirror is not null)
            await mirror.UserTurnAsync(threadId, author, source, grants?.ByChatAct == true, text, ct); // never throws
        if (edits is not null) await edits.AnsweredAsync(state.Project, state.Tracker, state.TicketKey, ct); // never throws
        if (asked is null) return new(state, Answered: false, decision);
        if (!pendingQuestions.TryTake(state.JobId, asked))
            return new(await UndecideAsync(state, ct), Answered: false);

        await dialogueTransport.PublishAnswerAsync(
            state.JobId,
            new DialogAnswer(asked.Question.QuestionId, text, null, DateTimeOffset.UtcNow, userId), ct);
        return new(state, Answered: true);
    }

    // 2026-12-14-666cd: the one answer a PoC variable question takes; null while the PoC does not hold it set after the ask.
    private async Task<string?> FixedTextAsync(ConversationState open, PendingQuestion asked, CancellationToken ct) =>
        open.PocId is { } pocId && pocVariables is not null
            ? await pocVariables.FixedTextAsync(pocId, asked.Question.PocVariable!, asked.AskedAt, ct)
            : null;

    /// <summary>Takes back the decision recorded on the last stored message; it decided nothing.</summary>
    public Task<ConversationState> UndecideAsync(ConversationState state, CancellationToken ct) =>
        SettleAsync(state, applied: false, ct);

    /// <summary>2026-11-11-205fe review: marks the decision on the last stored message applied — it decided its card.</summary>
    public Task<ConversationState> AppliedAsync(ConversationState state, CancellationToken ct) =>
        SettleAsync(state, applied: true, ct);

    private async Task<ConversationState> SettleAsync(ConversationState state, bool applied, CancellationToken ct) =>
        state.Transcript.Count == 0 || state.Transcript[^1].Decision is null
            ? state
            : await sessions.SettleDecisionAsync(state.Platform, state.ThreadId!, state.Transcript[^1], applied, ct) ?? state;
}
