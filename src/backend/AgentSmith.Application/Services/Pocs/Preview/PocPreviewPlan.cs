namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: what PocPreviewRender gathered for one preview run — its namespace and host, the dev image of the
/// template version (by digest, its registry and repository apart for the follow), the replicas (1 wakes, 0 sleeps), the
/// branch head whose folder the wake syncs (null for a sleep) and the origin allowed to frame it. 2026-12-10-0bcea: and that
/// folder's files as the wake read them, so the sync pushes them without reading the branch again.
/// </summary>
public sealed record PocPreviewPlan(
    string Namespace, string Host, string Registry, string Repository, string Digest, int Replicas, string TemplateVersion,
    string? HeadSha, string FrameAncestors)
{
    public string Image => $"{Registry}/{Repository}@{Digest}";

    public bool Wakes => Replicas > 0;

    public IReadOnlyList<AgentSmith.Contracts.Sandbox.ReferenceSetFile> Files { get; init; } = [];
}
