using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the three acts a chat thread performs on its conversation, each an operator MCP tool call as the
/// person — open it with the first message, say something in it, decide or reshape its proposal card.
/// </summary>
internal sealed class ChatConversationCalls(IChatToolCalls tools)
{
    public bool IsAvailable => tools.IsAvailable;

    /// <summary>work_it_out open: the conversation on the link's minted dialog id, project and ticket.</summary>
    public Task<ChatToolAnswer> OpenAsync(ClaimsPrincipal person, ChatThreadLink link, string text, CancellationToken ct) =>
        tools.CallAsync(person, "work_it_out", new Dictionary<string, string?>
        {
            ["action"] = "open", ["dialog_id"] = link.DialogId, ["text"] = text, ["project"] = link.Project,
            ["ticket_id"] = link.TicketId,
            ["source"] = new ChatThreadSource(link.Platform, link.ThreadId).Value,
        }, ct);

    /// <summary>send_message: a message in the conversation now at <paramref name="dialogId"/>.</summary>
    public Task<ChatToolAnswer> SendAsync(
        ClaimsPrincipal person, string dialogId, string text, ChatThreadSource source, CancellationToken ct) =>
        tools.CallAsync(person, "send_message", new Dictionary<string, string?>
        {
            ["dialog_id"] = dialogId, ["text"] = text, ["source"] = source.Value,
        }, ct);

    /// <summary>answer kind=proposal: a click on the card of <paramref name="proposalId"/>.</summary>
    public Task<ChatToolAnswer> AnswerAsync(
        ClaimsPrincipal person, string dialogId, string proposalId, string answer, ChatThreadSource source, CancellationToken ct) =>
        tools.CallAsync(person, "answer", new Dictionary<string, string?>
        {
            ["kind"] = "proposal", ["dialog_id"] = dialogId, ["proposal_id"] = proposalId, ["text"] = answer,
            ["source"] = source.Value,
        }, ct);
}
