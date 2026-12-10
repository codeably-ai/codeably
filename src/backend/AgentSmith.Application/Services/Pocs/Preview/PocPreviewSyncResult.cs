namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: how one push into a preview ended — whether the dev server took it, and the sentence for the
/// caller (what it wrote, or why nothing was sent or taken).</summary>
public sealed record PocPreviewSyncResult(bool Pushed, string Sentence)
{
    /// <summary>2026-12-10-0bcea: the dev server took the push (202) and builds it now; its status says when it is ready.
    /// False for a dev server of a template before 1.1.0, which answers 200 once it is done.</summary>
    public bool Building { get; init; }
}
