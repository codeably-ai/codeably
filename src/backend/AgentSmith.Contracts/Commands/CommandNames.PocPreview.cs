namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-07-77d3e: the steps of a PoC's preview runs (poc-preview-wake, poc-preview-sleep).</summary>
public static partial class CommandNames
{
    /// <summary>Gathers what the preview renders — the dev image of the branch's template version, its host, namespace,
    /// replicas and environment — refusing before anything is written.</summary>
    public const string PocPreviewRender = "PocPreviewRenderCommand";

    /// <summary>Seals the preview's own secrets (sync token, view key, preview schema) into its namespace.</summary>
    public const string PocPreviewSeal = "PocPreviewSealCommand";

    /// <summary>Commits the preview's file &lt;deploy_root&gt;/&lt;poc&gt;-preview.yaml to the GitOps repo.</summary>
    public const string PocPreviewCommit = "PocPreviewCommitCommand";

    /// <summary>Follows the Application poc-&lt;poc&gt;-preview until the dev server is ready.</summary>
    public const string PocPreviewFollow = "PocPreviewFollowCommand";

    /// <summary>Pushes the PoC's folder at the branch head into the woken preview.</summary>
    public const string PocPreviewSync = "PocPreviewSyncCommand";
}
