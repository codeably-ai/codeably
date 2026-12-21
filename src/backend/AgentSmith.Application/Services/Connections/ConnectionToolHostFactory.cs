using AgentSmith.Application.Services.Data;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Connections;

/// <summary>
/// 2026-12-20-7534g: opens a run's connections once, before its master's prompt is rendered — the selection for the run's
/// project and agent, then one session per MCP connection, its tools listed and narrowed to the entry's list. A connection
/// left out (unreachable, delegated, unapproved) leaves a trail line and the run goes on (fail open). The host is put on
/// the pipeline (ContextKeys.RunConnections), where a master's surface mounts it.
/// </summary>
public sealed class ConnectionToolHostFactory(
    ConnectionSelection selection, IMcpConnections clients, IDataLayer layer, DataAccessRecorder recorder, ConnectionTrail trail)
{
    /// <summary>The run's connections when this master <paramref name="mounts"/> them (a coding master; never a scan or
    /// observation master, whose input is untrusted, nor a design turn); null otherwise. A previous step's are dropped.</summary>
    public async Task<ConnectionToolHost?> OpenAsync(PipelineContext pipeline, bool mounts, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        pipeline.Remove(ContextKeys.RunConnections);
        if (!mounts) return null;
        var caller = RunAgentSeed.Caller(pipeline, null);
        var choice = selection.Select(caller.Project, caller.AgentId, caller.AgentProvider);
        if (pipeline.Text(ContextKeys.DeployWatchEnvironment) is { } environment) choice = choice.InEnvironment(environment); // 7534i
        foreach (var line in choice.Skipped) await trail.ShowAsync(pipeline, line, ct);
        var mcp = new List<OpenConnection>();
        foreach (var entity in choice.Mounted.Where(c => c.Type == ConnectionTypes.Mcp))
            if (await OpenOneAsync(pipeline, entity, ct) is { } open) mcp.Add(open);
        var databases = choice.Mounted.Where(c => c.Type == ConnectionTypes.Database).ToList();
        if (mcp.Count == 0 && databases.Count == 0) return null;
        var dataRead = databases.Count == 0 ? null : new DataReadToolHost(layer, [.. databases.Select(d => d.Id)], caller);
        var host = new ConnectionToolHost(mcp, databases, dataRead, recorder, caller);
        pipeline.Set(ContextKeys.RunConnections, host);
        return host;
    }

    private async Task<OpenConnection?> OpenOneAsync(PipelineContext pipeline, McpServerEntity entity, CancellationToken ct)
    {
        IMcpConnectionSession? session = null;
        try
        {
            session = await clients.OpenAsync(entity, ct);
            var listed = await session.ListToolsAsync(ct);
            return new OpenConnection(entity, session, [.. listed.Where(t => entity.Tools?.Contains(t.Name, StringComparer.Ordinal) == true)]);
        }
        catch (DataSourceException ex)
        {
            if (session is not null) await session.DisposeAsync();
            await trail.ShowAsync(pipeline, $"{ex.Message} It is left out of this run.", ct);
            return null;
        }
    }
}
