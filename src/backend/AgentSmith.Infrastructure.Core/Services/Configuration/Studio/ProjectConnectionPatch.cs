using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-20-7534b: one project's connections, replaced on its stored entry and nothing else of it — a write through
/// <see cref="RawProjectPatch"/> re-projects the repos and drops what the studio entity does not carry. Every name must
/// be one catalog connection, matched like every catalog reference (<see cref="ConfigNames"/>).
/// </summary>
internal static class ProjectConnectionPatch
{
    public static RawProjectEntry Apply(
        string project, IReadOnlyList<string> connections, IReadOnlyDictionary<string, RawProjectEntry> projects, ConfigCatalog catalog)
    {
        var entry = projects.GetValueOrDefault(project) ?? throw new ConfigurationException($"No project '{project}' is configured.");
        var unknown = connections.Where(name => catalog.McpServers.Count(m => ConfigNames.AreSame(m.Id, name)) != 1).ToList();
        if (unknown.Count > 0)
            throw new ConfigurationException(
                $"Referential integrity error(s): project '{project}' references unknown connection(s) {string.Join(", ", unknown.Select(n => $"'{n}'"))}");
        entry.McpServers = [.. connections.Distinct(ConfigNames.Comparer)];
        return entry;
    }
}
