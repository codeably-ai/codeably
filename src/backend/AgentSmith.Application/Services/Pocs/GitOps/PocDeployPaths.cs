using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-f674: where a PoC lives in the GitOps repo — its one file, and its folder of the folder-per-PoC
/// model (null with an empty deploy_root), which the next commit deletes.</summary>
public sealed record PocDeployPaths(string Poc, string File, string? LegacyFolder)
{
    /// <summary>2026-12-07-77d3e: the preview's file &lt;deploy_root&gt;/&lt;poc&gt;-preview.yaml, which a delete removes with the PoC's.</summary>
    public string? PreviewFile { get; init; }

    public static PocDeployPaths Of(PocTargetConfig target, string poc)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(poc, target.DeployFile(poc), target.LegacyDeployFolder(poc)) { PreviewFile = target.DeployFile(PocPreviewNames.File(poc)) };
    }

    /// <summary>2026-12-01-d644a: the sparse-clone paths a job on this PoC reads and writes — its file, its preview's file and
    /// its old folder.</summary>
    public IReadOnlyList<string> Patterns() =>
        [File, .. PreviewFile is null ? Array.Empty<string>() : [PreviewFile], .. LegacyFolder is null ? Array.Empty<string>() : [LegacyFolder + "/"]];
}
