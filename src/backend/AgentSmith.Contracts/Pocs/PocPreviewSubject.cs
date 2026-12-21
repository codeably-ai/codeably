using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3e: the Poc row as a preview run reads it — its key, address, target and branch place, whether it
/// keeps data in a database, and its preview's state, last activity (UTC ticks), template version and the dashboard origin
/// its workspace last asked from. 2026-12-14-666cd: and the PoC's plain variables (Poc.PlainVariablesJson), which the
/// preview's environment carries as the deployment's does.
/// 2026-12-20-7534j: read off its Previews row (<see cref="Id"/>). A branch preview has no PoC (<see cref="PocId"/> null): its
/// key is <see cref="Name"/> and <see cref="Address"/>, its place the ticket branch in <see cref="Repo"/> of
/// <see cref="Project"/>, and it keeps no data; the run resolves <see cref="SourceRepo"/> from the project.</summary>
public sealed record PocPreviewSubject(
    PreviewId Id, long? PocId, string Name, string Address, string Target, string Branch, string Folder, string? DatabaseKind,
    string? PreviewState, long? PreviewActiveAtTicks, string? PreviewTemplateVersion, string? PreviewOrigin = null,
    string? PlainVariablesJson = null)
{
    /// <summary>2026-12-20-7534j: the project of a branch preview; null for a PoC's.</summary>
    public string? Project { get; init; }

    /// <summary>2026-12-20-7534j: the project repository a branch preview reads, by name; null for a PoC's (its target's).</summary>
    public string? Repo { get; init; }

    /// <summary>2026-12-20-7534j: that repository as the run resolved it from the project's configuration.</summary>
    public RepoConnection? SourceRepo { get; init; }

    public bool IsBranch => PocId is null;

    /// <summary>Where the preview's own secrets live: a PoC's in SecretScope.PocPreview, a branch preview's in its own.</summary>
    public SecretScope SecretScope => PocId is { } poc ? SecretScope.PocPreview(poc) : SecretScope.Preview(Id.Value);
}
