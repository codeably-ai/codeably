namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-06-9801b: the card tools' texts by surface. A person's are the texts the dashboard's turn has always seen;
/// an agent's name no card and no heading — its counterpart reads the reply and nothing beside it.
/// </summary>
public static partial class MergedDialogTools
{
    private const string TruthDescription =
        "One line of plain prose: where what is wanted is described (an upload, the ticket, the conversation) and what the repositories already provide.";

    private const string SizeDescription = "one-spec, series or plan.";

    internal const string PersonOpenQuestionsDescription =
        "The questions only the operator can answer, for the draft's card: each {question, proposal, specIds}. Write the question and its proposal in the language the operator writes in; the proposal is a plain sentence with its reason and no leading label. The operator takes your proposal or answers differently; a question still open when they approve is filed as decided on your proposal. A later call replaces the list.";

    internal const string AgentOpenQuestionsDescription =
        "The questions only the operator can answer, kept with the draft: each {question, proposal, specIds}. Write the question and its proposal in the language your counterpart writes in; the proposal is a plain sentence with its reason and no leading label. List them in your reply too, numbered, each with its proposal: your reply is what your counterpart reads. Your counterpart takes your proposal or answers differently; a question still open when it decides the draft is filed as decided on your proposal. A later call replaces the list.";

    internal const string PersonNameDescription =
        "Names a conversation that has no name yet, for the heading above it: one line naming what it is about, in "
        + "the language you answer in. Call it before writing the reply. A conversation that has a name keeps it.";

    internal const string AgentNameDescription =
        "Names a conversation that has no name yet: one line naming what it is about, in the language you answer in. "
        + "Call it before writing the reply. A conversation that has a name keeps it.";
}
