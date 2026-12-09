using System.ComponentModel;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Config;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-12-09-44e4a: the repositories every configured connection discovered, read through the Config studio's own
/// <see cref="ConnectionDiscoveryReader"/> — a connection nothing was recorded for is discovered at once. The connections
/// are read side by side, so a turn waits one first discovery at most, and the read limit is shared between them, so
/// the answer is cut by count, never by the result bound. Composed with the dashboard API, like the reader.
/// </summary>
public sealed class AdminConnectionTools(
    IConfigStore configStore, IConfigurationLoader loader, ServerContext serverContext, ConnectionDiscoveryReader reader,
    AdminReadSettings settings)
{
    [Description("Lists the repositories each configured connection discovered (Azure DevOps, GitHub, GitLab …): per "
        + "connection when it was discovered, its last error, the repo count, and the repos whose name contains "
        + "nameContains (case-insensitive; all when empty) with their default branch, up to limit in all. Use it to find "
        + "the exact repositories for a project.")]
    public async Task<string> ReadConnectionRepos(
        string? nameContains = null, int? limit = null, CancellationToken cancellationToken = default)
    {
        var connections = configStore.GetConnections();
        if (connections.Count == 0) return "No connection is configured, so there are no discovered repositories.";
        var loaded = loader.LoadConfig(serverContext.ConfigPath).Connections.Keys;
        var rows = Math.Max(1, (int)Math.Ceiling(settings.Rows(limit) / (double)connections.Count));
        var views = await Task.WhenAll(connections.Select(c =>
            loaded.Any(k => ConfigNames.AreSame(k, c.Id))
                ? Read(c.Id, nameContains, rows, cancellationToken)
                : Task.FromResult<object>(new { Connection = c.Id, Status = "not in the loaded configuration; see the configuration findings" })));
        return AdminToolJson.Render(views);
    }

    private async Task<object> Read(string id, string? nameContains, int rows, CancellationToken cancellationToken)
    {
        ConnectionReposView? view;
        try
        {
            view = await reader.ReadAsync(id, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new { Connection = id, Error = ex.Message };
        }
        if (view is null) return new { Connection = id, Status = "not in the configuration store" };
        var matching = view.Repos
            .Where(r => string.IsNullOrWhiteSpace(nameContains) || r.Name.Contains(nameContains.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        return new
        {
            Connection = id, view.DiscoveredAt, view.LastAttemptAt, view.LastError,
            Discovering = view.Discovering ? true : (bool?)null,
            // Null until a discovery succeeded: unknown, not zero.
            view.RepoCount, Matching = view.DiscoveredAt is null ? (int?)null : matching.Count,
            Repos = matching.Take(rows).Select(r => new { r.Name, r.DefaultBranch }),
            Cut = matching.Count > rows ? $"showing {rows} of {matching.Count}; narrow nameContains or raise limit" : null,
        };
    }
}
