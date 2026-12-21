namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3e: what a preview run reads and writes on a PoC — its row, the PoC that already holds the preview's host
/// or key, its preview state, and the installation's awake counter (PocPreviewSlots), which a sleep, a failed wake and a
/// removed preview give back.
/// </summary>
public interface IPocPreviewStore
{
    Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct);

    /// <summary>The key of another live PoC on <paramref name="target"/> whose address is <paramref name="address"/> or whose
    /// key is <paramref name="key"/>, or null.</summary>
    Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct);

    /// <summary>Writes the preview's state (and the template version it runs, when given); leaving a slot-holding state for
    /// one that holds none gives the slot back.</summary>
    Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct);

    /// <summary>After a wake's commit: what it rendered, '&lt;host&gt; &lt;frame ancestors&gt;' (Previews.Rendered).</summary>
    Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct);

    /// <summary>Marks the preview active now (PreviewActiveAtTicks), so the sleeper leaves it awake.</summary>
    Task TouchAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-07-77d3f: a draft's removal takes the preview gate (the RunId of its Previews row) for its own run
    /// <paramref name="runId"/>, so no wake or sleep starts after it; null when taken, else the preview run under way that
    /// holds it (live as the run gate judges it with <paramref name="staleAfter"/>).</summary>
    Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct);

    /// <summary>After the PoC's deployment and its preview's file were deleted: no preview state, and its slot given back.</summary>
    Task ForgetAsync(long pocId, CancellationToken ct);
}
