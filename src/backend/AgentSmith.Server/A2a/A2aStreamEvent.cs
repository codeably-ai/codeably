namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: one event of a stream — a StreamResponse as the JSON-RPC result (its task or statusUpdate form),
/// or an error that ends the stream, or neither: a keepalive comment the client ignores.
/// </summary>
internal sealed record A2aStreamEvent(object? Result, A2aRpcError? Error = null)
{
    public static A2aStreamEvent Keepalive { get; } = new(Result: (object?)null);

    public bool IsKeepalive => Result is null && Error is null;

    public static A2aStreamEvent Of(A2aTask task) => new(new A2aTaskPayload(task));

    public static A2aStreamEvent Of(string id, A2aTaskStatus status) =>
        new(new A2aStatusUpdatePayload(new A2aStatusUpdate(id, id, status)));
}

/// <summary>2026-12-15-4d80b: A2A's TaskStatusUpdateEvent — the task, its context and its new status; no artifacts.</summary>
internal sealed record A2aStatusUpdate(string TaskId, string ContextId, A2aTaskStatus Status);

/// <summary>2026-12-15-4d80b: StreamResponse's statusUpdate form.</summary>
internal sealed record A2aStatusUpdatePayload(A2aStatusUpdate StatusUpdate);

/// <summary>2026-12-15-4d80b: what a streaming method opens — its first Task, resolved before the 200 is committed so a
/// refusal is still a plain JSON-RPC error, and the events that follow it until the stream closes.</summary>
internal sealed record A2aEventStream(A2aTask First, IAsyncEnumerable<A2aStreamEvent> Rest);

/// <summary>2026-12-15-4d80b: an A2A method that answers a stream of events (text/event-stream) rather than one result.</summary>
internal interface IA2aStreamingMethod
{
    string Name { get; }

    Task<A2aEventStream> OpenAsync(A2aCall call, CancellationToken ct);
}
