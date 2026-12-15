namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: SendStreamingMessage — SendMessage's send, then a stream: the Task taken right after it (SUBMITTED
/// until a new conversation opens, else WORKING — never the previous reply), the turn's milestones and its settled
/// status, then the stream closes. A new conversation is waited for until open within the call's budget, as SendMessage
/// does, so a refusal before it is still a plain JSON-RPC error. The send runs the turn on this replica, so its
/// milestones are seen.
/// </summary>
internal sealed class A2aSendStreamingMessage(A2aMessageSender sender, A2aTaskComposer composer, A2aTaskStream stream)
    : IA2aStreamingMethod
{
    public string Name => "SendStreamingMessage";

    public async Task<A2aEventStream> OpenAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var request = A2aSendRequest.Read(call.Params);
        var (conversation, sent) = await sender.SendAsync(request, call, ct);
        var view = await sender.OpenAsync(conversation, sent, call, ct);
        var landed = view is { Open: true } ? sent with { WasOpen = true } : sent;
        return new A2aEventStream(composer.Started(conversation, view),
            stream.FollowAsync(conversation, call.Authorization, landed, awaiting: false, call.Budget.Seconds, ct));
    }
}
