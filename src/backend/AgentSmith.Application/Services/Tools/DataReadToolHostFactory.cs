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
            .Where(c => c.Type == ConnectionTypes.Database && c.Mode == ConnectionModes.Technical && DataAccessRule.IsApproved(c, caller))
            .Select(c => c.Id).ToList();
        return readable.Count == 0 ? null : new DataReadToolHost(layer, readable, caller);
    }
}
