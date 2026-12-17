using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Infrastructure.Services.Providers.Argo;

/// <summary>
/// 2026-11-23-c81ec: Argo CD's REST API (v1) for one PoC target — the probe (version, then the session's userinfo, then
/// the token's expiry), the Application read and refresh, its live Deployments through the resource endpoint
/// (2026-12-01-f674: the ApplicationSet read and upsert are retired), the Application's change stream (2026-12-17-3524b). Never a sync, rollback or delete call.
/// </summary>
public sealed class ArgoCdClient(ArgoCdHttp http, PocArgoConfig argo, string token, TimeProvider clock) : IArgoCdClient
{
    public async Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken)
    {
        var (expiry, refusal) = ArgoTokenExpiry.Read(token);
        if (expiry is null) return new ArgoProbe(false, refusal!);
        await http.SendAsync(HttpMethod.Get, "api/version", null, cancellationToken);
        var info = await http.SendAsync(HttpMethod.Get, "api/v1/session/userinfo", null, cancellationToken);
        var loggedIn = info?["loggedIn"] is JsonValue value && value.TryGetValue<bool>(out var yes) && yes;
        var said = expiry.Sentence(clock.GetUtcNow(), argo.TokenWarnDays);
        return loggedIn
            ? new ArgoProbe(true, $"Argo CD {http.Server} takes the token. {said}")
            : new ArgoProbe(false, $"Argo CD {http.Server} does not take the token stored in token_secret. {said}");
    }

    public async Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken) =>
        await http.SendAsync(HttpMethod.Get, $"api/v1/applications/{Escape(name)}{Project("?")}", null, cancellationToken) is { } app
            ? ArgoApplicationRead.From(app) : null;

    public async Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken) =>
        await http.SendAsync(HttpMethod.Get, $"api/v1/applications/{Escape(name)}?refresh=normal{Project("&")}", null, cancellationToken) is { } app
            ? ArgoApplicationRead.From(app) : null;

    public async Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken)
    {
        if (await http.SendAsync(HttpMethod.Get, $"api/v1/applications/{Escape(application)}{Project("?")}", null, cancellationToken) is not { } app)
            return [];
        var live = new List<ArgoLiveDeployment>();
        foreach (var (ns, name) in ArgoDeploymentRead.Listed(app))
        {
            var query = $"namespace={Escape(ns)}&resourceName={Escape(name)}&group=apps&version=v1&kind=Deployment";
            // 2026-12-10-0bcea: Argo CD answers 400 (InvalidArgument, 'not found as part of application') for a Deployment
            // status.resources lists that is not live yet — a rollout still under way, not a refusal.
            var answer = await http.SendAsync(HttpMethod.Get, $"api/v1/applications/{Escape(application)}/resource?{query}", null,
                cancellationToken, HttpStatusCode.BadRequest);
            if (answer is not null && ArgoDeploymentRead.From(answer) is { } deployment) live.Add(deployment);
        }
        return live;
    }

    public async Task<string?> FindParentAsync(string child, ArgoParentHint hint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hint);
        if (await ChildAsync(child, cancellationToken) is { Parent: { } parent }) return parent;
        if (await http.SendAsync(HttpMethod.Get, $"api/v1/applications{Project("?")}", null, cancellationToken) is not { } list
            || list["items"] is not JsonArray items) return null;
        var found = items.OfType<JsonNode>()
            .Select(item => (Name: item["metadata"]?["name"] is JsonValue name && name.TryGetValue<string>(out var text) ? text : null,
                App: ArgoApplicationRead.From(item)))
            .Where(p => p.Name is not null && p.Name != child && hint.Matches(p.App.SourceRepoUrl, p.App.SourcePath))
            .Select(p => p.Name!).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    // 2026-12-17-3524b: the stream's query names its project in 'projects', where the Application calls take 'project'.
    public async IAsyncEnumerable<ArgoApplicationState> WatchApplicationAsync(
        string name, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var stream = await http.OpenStreamAsync($"api/v1/stream/applications?name={Escape(name)}{Project("&", "projects")}",
            cancellationToken);
        if (stream is null) yield break;
        await foreach (var result in stream.ResultsAsync(cancellationToken))
            yield return ArgoApplicationRead.From(result["application"] ?? new JsonObject());
    }

    // Argo CD answers 403 for an Application that does not exist (2026-12-01-2e9e): a child not created yet is none here.
    private async Task<ArgoApplicationState?> ChildAsync(string child, CancellationToken cancellationToken)
    {
        try
        {
            return await GetApplicationAsync(child, cancellationToken);
        }
        catch (ArgoCdException ex) when (ex.IsRefusal)
        {
            return null;
        }
    }

    // 2026-11-23-c81ed: with the project named, Argo CD answers 404 for an Application that does not exist to a token
    // that may read the project's Applications; without it, PermissionDenied — so a delete's follow could never see the
    // Application gone. 2026-11-30-c7d6: a target may leave the project empty; then none is named.
    private string Project(string separator, string key = "project") =>
        string.IsNullOrWhiteSpace(argo.Project) ? string.Empty : $"{separator}{key}={Escape(argo.Project)}";

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
