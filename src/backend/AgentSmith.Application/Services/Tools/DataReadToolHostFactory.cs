using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-20-7534c: builds data_read over the connections a piece of work was given — like design_read, only where it can
/// answer: the database connections among them that are technical and approve this run's agent. None, no tool.
/// 2026-12-20-7534d: and the delegated mail connections approving it, whose form (describe) is all an agent reads.
/// 2026-12-21-09b1a: and the technical mail connections approving it, which the data layer reads once a Test found them scoped.
/// </summary>
public sealed class DataReadToolHostFactory(IDataLayer layer, IConfigStore store)
{
    public DataReadToolHost? Create(PipelineContext pipeline, IReadOnlyList<string> assigned, long? pocId)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(assigned);
        var caller = RunAgentSeed.Caller(pipeline, pocId);
        var readable = store.GetMcpServers()
            .Where(c => assigned.Any(a => ConfigNames.AreSame(a, c.Id)))
            .Where(c => IsReadable(c) && DataAccessRule.IsApproved(c, caller))
            .Select(c => c.Id).ToList();
        return readable.Count == 0 ? null : new DataReadToolHost(layer, readable, caller);
    }

    private static bool IsReadable(McpServerEntity connection) =>
        (connection.Type == ConnectionTypes.Database && connection.Mode == ConnectionModes.Technical)
        || connection.Type == ConnectionTypes.Mail;
}
