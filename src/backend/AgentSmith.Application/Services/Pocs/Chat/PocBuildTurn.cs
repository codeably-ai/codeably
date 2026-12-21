using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: one turn of a PoC conversation, seeded by the turn runner and filled by its steps — the conversation
/// and the person whose message runs it, the PoC once shaped, the build sandbox and the snapshot a publish diffs against,
/// or the sentence why there is no sandbox. Disposing it keeps the sandbox for the next turn.
/// </summary>
public sealed class PocBuildTurn(string conversationId, string actor, long? pocId) : IAsyncDisposable
{
    private readonly List<string> _said = [];

    public string ConversationId { get; } = conversationId;

    public string Actor { get; } = actor;

    public long? PocId { get; set; } = pocId;

    public ResolvedProject? Project { get; set; }

    public PocBuildSandbox? Sandbox { get; private set; }

    public IPocBuildSandboxes? Keeper { get; private set; }

    public string? Refusal { get; set; }

    public IReadOnlyList<PocBuildEntry> Snapshot { get; set; } = [];

    /// <summary>2026-12-10-0bcec: the conversation's uploads, copied under /work/uploads when the turn opened.</summary>
    public IReadOnlyList<PocBuildUpload> Uploads { get; set; } = [];

    /// <summary>2026-12-14-666cd: the PoC's variables by name and kind when the turn opened — never a value.</summary>
    public IReadOnlyList<Contracts.Pocs.PocVariableState> Variables { get; set; } = [];

    /// <summary>2026-12-20-7534c: the connection names the PoC was given when the turn opened — what data_read offers.</summary>
    public IReadOnlyList<string> Connections { get; set; } = [];

    /// <summary>2026-12-14-666cc: the newest sketch the person accepted (Build it like this); null when none was.</summary>
    public PocBuildSketch? Sketch { get; set; }

    /// <summary>2026-12-10-0bceb: the output of the last push's red check; null once a push was checked green, went
    /// unchecked or had nothing to push.</summary>
    public string? CheckRed { get; set; }

    /// <summary>What the turn's steps said that the reply carries — a failed publish, a preview that did not sync.</summary>
    public IReadOnlyList<string> Said => _said;

    public void Say(string sentence) => _said.Add(sentence);

    public void Use(PocBuildSandbox sandbox, IPocBuildSandboxes keeper) => (Sandbox, Keeper) = (sandbox, keeper);

    public async ValueTask DisposeAsync()
    {
        if (Sandbox is { } sandbox && Keeper is { } keeper) await keeper.KeepAsync(sandbox);
        Sandbox = null;
    }
}
