using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the send SendMessage and SendStreamingMessage share — a message into a Work it out conversation over
/// the message route, as the agent surface. No taskId opens one on metadata.project (or the caller's only project); a
/// taskId continues an open one a person does not lead. Answers where the message lands (the mark taken before it).
/// </summary>
internal sealed class A2aMessageSender(A2aConversationTasks tasks, TalkRoutes routes, TalkTurnWait wait)
{
    public async Task<(string Conversation, TalkMark Sent)> SendAsync(A2aSendRequest request, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(call);
        var conversation = request.Conversation ?? TalkCaller.Mint();
        var before = await tasks.ViewAsync(conversation, call.Authorization, ct);
        if (request.Conversation is not null && !before.Open) throw A2aErrors.NotFound(conversation);
        if (before.LedByPage) throw A2aErrors.Unsupported(A2aTaskComposer.TakenOverText, conversation, A2aTaskStates.Canceled);
        var project = request.Conversation is null ? ProjectOf(request.Project, before) : null;
        try
        {
            await routes.SayAsync(conversation, request.Says, project, request.Decide?.ProposalId, call.Authorization, ct);
        }
        catch (TalkRouteRefusedException refused)
        {
            throw A2aRefusals.Of(refused, conversation);
        }
        return (conversation, before.Mark());
    }

    /// <summary>Within the call's budget until the conversation is open (or was when the message was sent); null when a
    /// read fails — the message was accepted, so a failed read is no error the caller would send it again for.</summary>
    public async Task<TalkView?> OpenAsync(string conversation, TalkMark sent, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sent);
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await wait.UntilAsync(Read, v => v.Open || sent.WasOpen, call.Budget.Left, ct);
        }
        catch (Exception unread) when (IsUnread(unread))
        {
            return null;
        }

        Task<TalkView> Read(CancellationToken token) => routes.ReadAsync(conversation, call.Authorization, token);
    }

    /// <summary>A read that failed for a reason the caller cannot act on by sending again: the route, the wire or the body.</summary>
    public static bool IsUnread(Exception failed) =>
        failed is HttpRequestException or JsonException or TalkRouteRefusedException;

    // The project as the catalog spells it, names compared as configuration names are; else the caller's only one.
    private static string ProjectOf(string? named, TalkView before)
    {
        var allowed = string.Join(", ", before.Projects);
        if (named is null)
            return before.Projects.Count == 1 ? before.Projects[0]
                : throw A2aErrors.Params($"Name the project to open a conversation in as metadata.project; you may in: {allowed}.");
        return before.Projects.FirstOrDefault(p => ConfigNames.Comparer.Equals(p, named))
            ?? throw A2aErrors.Params($"There is no project {named} you may open a conversation in; you may in: {allowed}.");
    }
}
