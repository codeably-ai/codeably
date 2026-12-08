using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// The durable binding of runs to the chat threads they report to. Every replica reads the open
/// bindings, so the writes that decide who speaks — binding a run, posting a question and posting
/// the outcome — are conditional: exactly one caller wins each, and only the winner posts.
/// 2026-12-06-d153e: a run is bound when its ticket is one a chat-linked conversation follows; a thread may hold
/// several bindings.
/// </summary>
public interface IChatRunBindingStore
{
    /// <summary>Binds the run to its thread unless it already is; false when another caller bound it first.</summary>
    Task<bool> TryBindAsync(ChatRunBindingFact binding, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatRunBindingFact>> ListOpenAsync(CancellationToken cancellationToken);

    /// <summary>2026-12-06-d153e: the runs in these projects on these tickets that no thread holds yet, in one read.
    /// The caller pairs project and ticket; this read narrows by each alone.</summary>
    Task<IReadOnlyList<ChatRunCandidate>> ListUnboundRunsAsync(
        IReadOnlyCollection<string> projects, IReadOnlyCollection<string> ticketIds, CancellationToken cancellationToken);

    /// <summary>Records the question as the one posted to the thread. False when it already is,
    /// or when the binding is closed — the caller then posts nothing. 2026-12-06-d153e:
    /// <paramref name="answerableJson"/> is the question when it is posted with its buttons, null when it is posted as
    /// information; a question first posted as information may be recorded once more with its buttons.</summary>
    Task<bool> TryRecordQuestionAsync(
        string runId, string questionId, string? answerableJson, CancellationToken cancellationToken);

    /// <summary>Closes the binding. True for exactly one caller — the one that posts the outcome.</summary>
    Task<bool> TryCloseAsync(string runId, CancellationToken cancellationToken);
}
