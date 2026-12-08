using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the proposal card in a linked thread. Its question id is the proposal id, so a click names the
/// card it was made on; it carries approve, reject and the offered shapes, and the conversation's dashboard address.
/// Only the caller that takes a card off the link clears its buttons, so two replicas never clear one twice.
/// 2026-12-08-8126a: a configuration proposal is a plain line pointing at the dashboard, with no buttons.
/// </summary>
internal sealed class ChatThreadCards(
    ChatThreadLinks links, ChatThreadMirror mirror, ChatThreadAdapters threads, SpecDialogOutcomeComposer composer,
    ChatConversationAddress address, ILogger<ChatThreadCards> logger) : IChatThreadCards
{
    internal const string Replaced = "Replaced by a newer proposal";
    internal const string CardTitle = "Proposal";

    public Task ProposeAsync(ConversationState state, OutcomeProposal proposal, string proposalId, CancellationToken ct) =>
        GuardAsync(state, async (target, dialogId) =>
        {
            var link = target.Link;
            if (link.CardProposalId == proposalId) return; // this card already stands in the thread
            if (link.CardProposalId is { } older && older != proposalId) await ClearAsync(link, older, Replaced, ct);
            if (proposal is ConfigChangeOutcome)
            {
                await threads.PostAsync(ChatThreadMirror.ThreadOf(link), DashboardOnly(state, proposal, link, dialogId), ct);
                return;
            }
            var posted = await threads.TryPostQuestionAsync(ChatThreadMirror.ThreadOf(link), Card(state, proposal, proposalId, link, dialogId), ct);
            if (posted?.Id is { } messageId) await links.SetCardAsync(link, messageId, proposalId, ct);
        });

    public Task ClearAsync(ConversationState state, string proposalId, string outcome, CancellationToken ct) =>
        GuardAsync(state, (target, _) => ClearAsync(target.Link, proposalId, outcome, ct));

    private async Task ClearAsync(Infrastructure.Persistence.Entities.ChatThreadLink link, string proposalId, string outcome, CancellationToken ct)
    {
        if (link.CardMessageId is not { } messageId || !await links.TakeCardAsync(link, proposalId, ct)) return;
        await threads.ClearQuestionAsync(ChatThreadMirror.ThreadOf(link), messageId, CardTitle, outcome, ct);
    }

    private DialogQuestion Card(
        ConversationState state, OutcomeProposal proposal, string proposalId, Infrastructure.Persistence.Entities.ChatThreadLink link,
        string dialogId) =>
        new(proposalId, QuestionType.Approval, composer.ComposeConfirmation(proposal).In(SpecDialogMarkup.ChatMrkdwn),
            Context: address.For(link.SessionId ?? state.JobId, dialogId) is { } url
                ? SpecDialogMarkup.ChatMrkdwn.Link("Open it in codeably", url) : null,
            Choices: OutcomeShapes.For(proposal, bound: state.TicketKey is not null), DefaultAnswer: "", TimeSpan.Zero);

    // 2026-12-08-8126a: no buttons — a configuration change is approved on the dashboard, which shows it before and after.
    private string DashboardOnly(
        ConversationState state, OutcomeProposal proposal, Infrastructure.Persistence.Entities.ChatThreadLink link, string dialogId)
    {
        var m = SpecDialogMarkup.ChatMrkdwn;
        var text = composer.ComposeDashboardOnly(proposal).In(m);
        return address.For(link.SessionId ?? state.JobId, dialogId) is { } url ? $"{text} {m.Link("Open it in codeably", url)}" : text;
    }

    private async Task GuardAsync(ConversationState state, Func<ChatThreadTarget, string, Task> act)
    {
        var dialogId = DialogTarget.Of(state);
        try
        {
            if (await links.ForDialogAsync(dialogId, CancellationToken.None) is not { } target) return;
            await mirror.AnnounceAsync(target, dialogId, CancellationToken.None);
            await act(target, dialogId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The proposal card of dialog {DialogId} could not be shown in its chat thread", dialogId);
        }
    }
}
