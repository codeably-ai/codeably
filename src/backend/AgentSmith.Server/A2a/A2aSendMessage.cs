using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: SendMessage — a message into a Work it out conversation over the message route, as the agent
/// surface. No taskId opens one on metadata.project (or the caller's only project) and waits until it is open, even with
/// returnImmediately, so its id resolves at once; a blocking call then waits until the turn answers. Both waits share
/// the call's one budget; past it the task reads WORKING with a status text naming the value, the reason and the key.
/// The state answered is taken against where the message landed, never an earlier reply; a returnImmediately call
/// still waits until the message has landed, so a GetTask after it reads this message's state. 2026-12-15-4d80b: the
/// send itself is <see cref="A2aMessageSender"/>'s, shared with SendStreamingMessage. 2026-12-15-4d80c: an inline push
/// config is checked before the send and stored once the conversation is open (<see cref="A2aPushOnSend"/>).
/// </summary>
internal sealed class A2aSendMessage(
    A2aConversationTasks tasks, A2aMessageSender sender, TalkRoutes routes, TalkTurnWait wait, A2aPushOnSend push) : IA2aMethod
{
    public string Name => "SendMessage";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var request = A2aSendRequest.Read(call.Params);
        var inline = await push.BeforeAsync(request, call, ct);
        var (conversation, sent) = await sender.SendAsync(request, call, ct);
        return new A2aTaskPayload(await AnswerAsync(request, conversation, sent, inline, call, ct));
    }

    private async Task<A2aTask> AnswerAsync(
        A2aSendRequest request, string conversation, TalkMark sent, A2aPushConfigRequest? inline, A2aCall call, CancellationToken ct)
    {
        var (view, landed) = await WaitAsync(request, conversation, sent, inline, call, ct);
        if (view is null) return new A2aTask(conversation, conversation, new A2aTaskStatus(A2aTaskStates.Working));
        if (view.Closed(landed))
            throw A2aErrors.NotFound(conversation, $"Conversation {conversation} is not open any more, so no turn runs for "
                + "this message: it was closed or deleted. Send a message without a taskId to open a new one.");
        var past = view.Open && !request.ReturnImmediately && A2aTaskState.Of(view, landed) == A2aTaskStates.Working;
        return await ComposeAsync(conversation, view, landed, request.HistoryLength, call,
            past ? call.Budget.StillWorking(conversation) : null, ct);
    }

    // The message was accepted: a filed-work read that fails leaves the artifacts out rather than failing the call.
    private async Task<A2aTask> ComposeAsync(
        string conversation, TalkView view, TalkMark landed, int? historyLength, A2aCall call, string? status, CancellationToken ct)
    {
        try
        {
            return await tasks.TaskAsync(conversation, view, landed, historyLength, withArtifacts: true, call.Authorization, ct, status);
        }
        catch (Exception unread) when (A2aMessageSender.IsUnread(unread))
        {
            return await tasks.TaskAsync(conversation, view, landed, historyLength, withArtifacts: false, call.Authorization, ct, status);
        }
    }

    // Within the call's one budget: a new conversation until it is open, then until the message has landed
    // (returnImmediately) or the turn answered it. Once open, the mark counts it as open: a conversation deleted
    // mid-wait is closed. Once the message is accepted, a failed read is no error — the caller would send it again
    // and start a second turn — so the view is then none.
    private async Task<(TalkView? View, TalkMark Landed)> WaitAsync(
        A2aSendRequest request, string conversation, TalkMark sent, A2aPushConfigRequest? inline, A2aCall call, CancellationToken ct)
    {
        var view = await sender.OpenAsync(conversation, sent, call, ct);
        await push.AfterAsync(conversation, view, view is { Open: true } ? sent with { WasOpen = true } : sent, inline, call, ct);
        if (view is null || !view.Open) return (view, sent);
        try
        {
            var landed = sent with { WasOpen = true };
            Func<TalkView, bool> done = request.ReturnImmediately ? v => Landed(v, landed) : v => v.Settled(landed) || v.LedByPage;
            return (await wait.UntilAsync(Read, done, call.Budget.Left, ct), landed);
        }
        catch (Exception unread) when (A2aMessageSender.IsUnread(unread))
        {
            return (null, sent);
        }

        Task<TalkView> Read(CancellationToken token) => routes.ReadAsync(conversation, call.Authorization, token);
    }

    // The message is in the conversation: the transcript grew past where it was sent, the turn asks anew, or it answered.
    private static bool Landed(TalkView view, TalkMark sent) =>
        view.Transcript.Count > sent.SentAt || view.AskedId != sent.AskedBefore || view.Settled(sent) || view.LedByPage;
}
