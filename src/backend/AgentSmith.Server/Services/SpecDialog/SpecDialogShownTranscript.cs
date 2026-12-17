using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// The stored transcript as the dashboard shows it. The store keeps every reply whole — it is
/// the design master's memory — so the draft is taken out here, where the reply is shown, and
/// only from what the assistant said: an operator who pastes a draft reads it back as written.
/// </summary>
internal static class SpecDialogShownTranscript
{
    /// <summary>2026-12-17-b7c1: the turns a person reads. A digest is the model's condensed memory of older turns,
    /// stored beside them; every turn it folds is still shown, so the digest itself is not.</summary>
    internal static IReadOnlyList<TranscriptTurn> Shown(IReadOnlyList<TranscriptTurn> transcript) =>
        [.. transcript.Where(turn => turn.Kind != SpecDialogTurnKind.Digest)];

    internal static IReadOnlyList<SpecDialogTurnView> Turns(IReadOnlyList<TranscriptTurn> transcript) =>
        [.. Shown(transcript).Select(turn => new SpecDialogTurnView(
            turn.Role.ToString().ToLowerInvariant(),
            turn.Role == TranscriptRole.Assistant ? SpecDialogDraftBlocks.Strip(turn.Text) : turn.Text,
            turn.At,
            Applied(turn)?.ToString().ToLowerInvariant())
        {
            RunId = turn.RunId, // 2026-11-10-d854c
            FrameworkLine = turn.Kind is SpecDialogTurnKind.Notice or SpecDialogTurnKind.Filing ? true : null, // b471b
        })];

    /// <summary>2026-11-11-205fe review: a decision that names a proposal shows only once the decision path marked it
    /// applied; a row from before 205fe names none and shows as stored.</summary>
    private static SpecDialogDecision? Applied(TranscriptTurn turn) =>
        turn.DecisionProposalId is null || turn.DecisionApplied == true ? turn.Decision : null;

    /// <summary>
    /// The last assistant turn that carried a draft, as an index into <see cref="Turns"/>. No index travels with the proposal: live,
    /// its push follows the reply it came from, and the stored transcript is whole, so the
    /// turn that carried the latest draft is found where it was said.
    /// </summary>
    internal static int? CardTurn(IReadOnlyList<TranscriptTurn> stored)
    {
        var transcript = Shown(stored); // the index points into Turns, which leaves digests out
        for (var index = transcript.Count - 1; index >= 0; index--)
            if (transcript[index].Role == TranscriptRole.Assistant
                && SpecDialogDraftBlocks.Contains(transcript[index].Text))
                return index;
        return null;
    }
}
