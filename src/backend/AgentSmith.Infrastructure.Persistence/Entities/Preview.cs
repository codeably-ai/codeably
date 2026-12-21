namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-21-20d2: one preview app's state (table Previews) — a PoC's (<see cref="Models.PreviewKinds.Poc"/>, one row per
/// PoC at most, deleted with it) or a project branch's (<see cref="Models.PreviewKinds.Branch"/>, 7534j). It took over the
/// six Pocs.Preview* columns, which stay in the table unmapped until a later release drops them. No row: never woken.
/// </summary>
public sealed class Preview
{
    public long Id { get; set; }

    /// <summary>One of PreviewKinds.</summary>
    public string Kind { get; set; } = Models.PreviewKinds.Poc;

    /// <summary>The PoC a poc preview belongs to; null for a branch preview.</summary>
    public long? PocId { get; set; }

    /// <summary>One of PocPreviewStates; null: never woken (or forgotten after its deployment was deleted).</summary>
    public string? State { get; set; }

    /// <summary>When the preview was last active — a chat message, a sync, a visible workspace (UTC ticks); the sleeper puts
    /// it to sleep pocs.preview.idle_seconds after.</summary>
    public long? ActiveAtTicks { get; set; }

    /// <summary>The template version whose dev image the preview runs.</summary>
    public string? TemplateVersion { get; set; }

    /// <summary>The preview's run gate — the last wake or sleep run, claimed with a compare-and-swap, apart from its PoC's
    /// own gate (Poc.LastRunId), so a running publish never blocks the preview.</summary>
    public string? RunId { get; set; }

    /// <summary>The dashboard origin the workspace last asked from — who may frame the preview when dialogue.dashboard_url
    /// is not set.</summary>
    public string? Origin { get; set; }

    /// <summary>What the last committed wake rendered, '&lt;host&gt; &lt;frame ancestors&gt; &lt;variables stamp&gt;'.</summary>
    public string? Rendered { get; set; }

    /// <summary>2026-12-20-7534j: a branch preview's project; null for a PoC's. With <see cref="Ticket"/> unique.</summary>
    public string? Project { get; set; }

    /// <summary>2026-12-20-7534j: the ticket whose branch a branch preview shows.</summary>
    public string? Ticket { get; set; }

    /// <summary>2026-12-20-7534j: that ticket's work branch, codeably/&lt;ticket&gt;.</summary>
    public string? Branch { get; set; }

    /// <summary>2026-12-20-7534j: the project repository the branch is read from, by name.</summary>
    public string? Repo { get; set; }

    /// <summary>2026-12-20-7534j: the folder holding TEMPLATE_VERSION; empty for the repository's root.</summary>
    public string? Folder { get; set; }

    /// <summary>2026-12-20-7534j: the PoC target the branch preview runs on.</summary>
    public string? Target { get; set; }

    /// <summary>2026-12-20-7534j: the branch preview's key — its namespace poc-&lt;key&gt;-preview, its host &lt;key&gt;-preview.</summary>
    public string? Key { get; set; }
}
