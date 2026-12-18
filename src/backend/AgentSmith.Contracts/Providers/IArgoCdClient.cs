namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-11-23-c81ec: one PoC target's Argo CD, read through its API with an AppProject role token. Reads and a refresh
/// only (2026-12-01-f674: the ApplicationSet upsert is retired) — never a sync, rollback or delete call: Argo's automated sync applies what the GitOps
/// commit put on the branch. A call that cannot be answered throws <see cref="Exceptions.ArgoCdException"/>.
/// </summary>
public interface IArgoCdClient
{
    /// <summary>Whether Argo CD is reachable and takes the token, and how long the token still holds.</summary>
    Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken);

    /// <summary>The Application's sync, health and last operation, or null when Argo CD knows none of that name.</summary>
    Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken);

    /// <summary>Asks Argo CD to compare the Application with its source now (refresh=normal); null when it knows none.</summary>
    Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken);

    /// <summary>2026-12-10-0bcea: the name of the Application that manages <paramref name="child"/> — the child's tracking
    /// label or annotation, or, while the child does not exist yet, the project's Application <paramref name="hint"/>
    /// matches; null when none is found or several match.</summary>
    Task<string?> FindParentAsync(string child, ArgoParentHint hint, CancellationToken cancellationToken);

    /// <summary>2026-11-30-c7d6: every live Deployment the Application tracks (its status.resources of kind Deployment),
    /// empty when it holds none or Argo CD knows no Application of that name.</summary>
    Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken);

    /// <summary>2026-12-17-3524b: the Application's changes as Argo CD streams them (api/v1/stream/applications), one state
    /// per event; the request goes out on the first MoveNextAsync. It ends when the stream ends, answers 404 or sends an
    /// error line; a refused token throws a refusal, an unreachable server or a broken body a transient
    /// <see cref="Exceptions.ArgoCdException"/>.</summary>
    IAsyncEnumerable<ArgoApplicationState> WatchApplicationAsync(string name, CancellationToken cancellationToken);
}
