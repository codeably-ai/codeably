using System.Runtime.CompilerServices;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Tests.Pocs.Argo;

/// <summary>2026-11-23-c81ec: an Argo CD in memory — a script of readings (Application, live Deployment) each poll takes the next of, the last one repeating.</summary>
internal sealed class FakeArgoCd : IArgoCdClient, IArgoCdClientFactory
{
    internal List<(ArgoApplicationState? App, IReadOnlyList<ArgoLiveDeployment> Live)> Readings { get; } = [];

    internal List<string> Refreshed { get; } = [];

    internal ArgoCdException? Refusal { get; set; }

    private int _polls;

    internal int Polls => _polls;

    public IArgoCdClient Create(PocArgoConfig argo) => this;

    public IArgoCdClient Create(PocArgoConfig argo, string token) => this;

    public Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken) => Task.FromResult(new ArgoProbe(true, "takes the token"));

    public Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken)
    {
        if (Refusal is not null) throw Refusal;
        var index = Math.Min(_polls, Readings.Count - 1);
        _polls++;
        return Task.FromResult(index < 0 ? null : Readings[index].App);
    }

    public Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken)
    {
        Refreshed.Add(name);
        return Task.FromResult<ArgoApplicationState?>(null);
    }

    /// <summary>2026-12-10-0bcea: the app-of-apps FindParentAsync answers; the hints it was asked with.</summary>
    internal string? Parent { get; set; }

    internal List<ArgoParentHint> ParentAsked { get; } = [];

    public Task<string?> FindParentAsync(string child, ArgoParentHint hint, CancellationToken cancellationToken)
    {
        ParentAsked.Add(hint);
        return Task.FromResult(Parent);
    }

    public Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken) =>
        Task.FromResult(Readings.Count == 0 ? [] : Readings[Math.Min(_polls - 1, Readings.Count - 1)].Live);

    /// <summary>2026-12-17-3524b: the Application watch each WatchApplicationAsync opens; by default one that yields
    /// nothing until it is cancelled. How many were opened and how many closed.</summary>
    internal Func<CancellationToken, IAsyncEnumerable<ArgoApplicationState>>? Watch { get; set; }

    private int _watches;
    private int _closed;

    internal int Watches => _watches;

    internal int Closed => _closed;

    public IAsyncEnumerable<ArgoApplicationState> WatchApplicationAsync(string name, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _watches);
        return (Watch ?? Silent)(cancellationToken);
    }

    private async IAsyncEnumerable<ArgoApplicationState> Silent([EnumeratorCancellation] CancellationToken token)
    {
        try
        {
            await Task.Delay(Timeout.Infinite, token);
            yield break;
        }
        finally
        {
            Interlocked.Increment(ref _closed);
        }
    }
}
