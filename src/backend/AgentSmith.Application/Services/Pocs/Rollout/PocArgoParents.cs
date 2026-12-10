using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-12-10-0bcea: how a follow recognises the target's app-of-apps — an Application over the GitOps repo (as
/// pocs.targets[].argo.repo_url names it, or as the GitOps connection's clone URL) at the target's deploy_root.
/// </summary>
public sealed class PocArgoParents(PocTargetRepos repos)
{
    public ArgoParentHint? Of(AgentSmithConfig config, PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(target);
        var urls = new[] { target.Argo?.RepoUrl, repos.GitOps(config, target).Repo?.Url }
            .Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return urls.Count == 0 ? null : new ArgoParentHint(urls, target.DeployRoot ?? string.Empty);
    }
}
