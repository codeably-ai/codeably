namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-20-7534j: what a wake's claim is bounded by — pocs.preview.max_awake across the installation, and for a
/// ticket branch preview pocs.preview.max_awake_per_project in its project; null bounds nothing.</summary>
public sealed record PreviewBounds(int? MaxAwake, int? MaxAwakePerProject = null);
