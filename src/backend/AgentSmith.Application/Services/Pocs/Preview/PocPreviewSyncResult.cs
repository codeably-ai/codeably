namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: how one push into a preview ended — whether the dev server took it, and the sentence for the
/// caller (what it wrote, or why nothing was sent or taken).</summary>
public sealed record PocPreviewSyncResult(bool Pushed, string Sentence);
