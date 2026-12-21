namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3e: what a preview run reads and writes on a PoC — its row, the PoC that already holds the preview's host
/// or key, its preview state, and the installation's awake counter (PocPreviewSlots), which a sleep, a failed wake and a
/// removed preview give back. 2026-12-20-7534j: the PoC-keyed members stay; a run's steps address the Previews row by its
/// <see cref="PreviewId"/>, which a branch preview is known by alone.
/// </summary>
public interface IPocPreviewStore
{
    Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-20-7534j: the subject of a Previews row — a PoC's or a branch preview's.</summary>
    Task<PocPreviewSubject?> ReadAsync(PreviewId previewId, CancellationToken ct);

    /// <summary>The key of another live PoC on <paramref name="target"/> whose address is <paramref name="address"/> or whose
    /// key is <paramref name="key"/>, or null.</summary>
    Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct);

    /// <summary>2026-12-20-7534j: who else's preview on <paramref name="target"/> takes the namespace of <paramref name="name"/>
    /// or the host of <paramref name="address"/> — a PoC (a PoC's preview is named after its key and its address) or a ticket
    /// branch preview (after its key alone) — named; null when nobody. The preview <paramref name="self"/> and its own PoC do
    /// not count.</summary>
    Task<string?> KeyHolderAsync(string target, string name, string address, PreviewId self, CancellationToken ct);

    /// <summary>Writes the preview's state (and the template version it runs, when given); leaving a slot-holding state for
    /// one that holds none gives the slot back.</summary>
    Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct);

    Task RecordAsync(PreviewId previewId, string state, string? templateVersion, CancellationToken ct);

    /// <summary>After a wake's commit: what it rendered, '&lt;host&gt; &lt;frame ancestors&gt;' (Previews.Rendered).</summary>
    Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct);

    Task RecordRenderedAsync(PreviewId previewId, string rendered, CancellationToken ct);

    /// <summary>Marks the preview active now (PreviewActiveAtTicks), so the sleeper leaves it awake.</summary>
    Task TouchAsync(long pocId, CancellationToken ct);

    Task TouchAsync(PreviewId previewId, CancellationToken ct);

    /// <summary>2026-12-07-77d3f: a draft's removal takes the preview gate (the RunId of its Previews row) for its own run
    /// <paramref name="runId"/>, so no wake or sleep starts after it; null when taken, else the preview run under way that
    /// holds it (live as the run gate judges it with <paramref name="staleAfter"/>).</summary>
    Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct);

    /// <summary>After the PoC's deployment and its preview's file were deleted: no preview state, and its slot given back.</summary>
    Task ForgetAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-21-5fc2: the ticket branch previews of <paramref name="project"/>.</summary>
    Task<IReadOnlyList<BranchPreview>> BranchesAsync(string project, CancellationToken ct);

    /// <summary>2026-12-21-5fc2: <see cref="ClaimForRunAsync(long, string, TimeSpan, CancellationToken)"/> on a Previews row.</summary>
    Task<string?> ClaimForRunAsync(PreviewId previewId, string runId, TimeSpan staleAfter, CancellationToken ct);

    /// <summary>2026-12-21-5fc2: a removed branch preview's row gone, its slots given back first.</summary>
    Task DeleteAsync(PreviewId previewId, CancellationToken ct);
}
