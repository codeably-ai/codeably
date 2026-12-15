namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: A2A's Task — here a Work it out conversation: id and contextId are both its dialog id.
/// Artifacts and history are left out (null) where the call did not ask for them.</summary>
internal sealed record A2aTask(
    string Id, string ContextId, A2aTaskStatus Status, IReadOnlyList<A2aArtifact>? Artifacts = null,
    IReadOnlyList<A2aMessage>? History = null);

/// <summary>2026-12-15-4d80a: A2A's TaskStatus — the state as its proto name, what codeably said, and when the
/// conversation last moved.</summary>
internal sealed record A2aTaskStatus(string State, A2aMessage? Message = null, string? Timestamp = null);

/// <summary>2026-12-15-4d80a: A2A's Artifact — here one ticket the conversation filed.</summary>
internal sealed record A2aArtifact(string ArtifactId, IReadOnlyList<A2aPart> Parts, string? Name = null);

/// <summary>2026-12-15-4d80a: SendMessage's result, the oneof payload's task form — StreamResponse's task form too.</summary>
internal sealed record A2aTaskPayload(A2aTask Task);

/// <summary>2026-12-15-4d80a: ListTasks' result; nextPageToken is empty on the last page.</summary>
internal sealed record A2aTaskList(IReadOnlyList<A2aTask> Tasks, string NextPageToken, int PageSize, int TotalSize);
