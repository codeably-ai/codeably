using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: one commit of a preview — the PoC, its target and GitOps repo, the plan, the seal (a sleep keeps
/// what the file holds), the plain environment, pocs.preview and the pocs.gitops bounds. 2026-12-14-666cd: and what the
/// wake's seal took of the PoC's own variables (none for a sleep).</summary>
public sealed record PocPreviewCommitJob(
    PocPreviewSubject Poc, PocTargetConfig Target, RepoConnection Repo, PocPreviewPlan Plan, PocSealResult Seal,
    IReadOnlyList<PocPlainVariable> Env, PocPreviewConfig Preview, PocGitOpsConfig Bounds,
    PocPreviewVariables? Variables = null);
