namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-07-77d3c: where the starter Application reads its chart — the GitOps repo as Argo CD knows it
/// (pocs.targets[].argo.repo_url, else the GitOps clone URL) and the branch Install wrote the chart to.</summary>
public sealed record PocStarterSource(string RepoUrl, string Branch);
