using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-20-7534c: the database half of a connection, both directions. A provider, when named, is sqlserver or
/// postgres; a database without one (or without a connection-string secret) is stored but not read — the connector says
/// which is missing. Its slice lists each table once with at least one column, and
/// a masked column is one of its table's columns. A slice not sent leaves the stored one alone; an MCP server holds none.
/// </summary>
internal static class DatabaseConnectionFields
{
    public static IReadOnlyList<ConnectionSliceTable> Slice(RawMcpServerEntry raw) =>
        [.. raw.Slice.Select(t => new ConnectionSliceTable(t.Name, [.. t.Columns], [.. t.Masked]))];

    public static void Apply(McpServerEntity entity, RawMcpServerEntry raw)
    {
        if (raw.Type != ConnectionTypes.Database)
        {
            (raw.Provider, raw.Slice, raw.AgentRowLimit) = (null, [], null);
            return;
        }
        var provider = string.IsNullOrWhiteSpace(entity.Provider) ? null : entity.Provider.Trim().ToLowerInvariant();
        if (provider is not null && !PocDatabaseProviders.All.Contains(provider, StringComparer.Ordinal))
            throw new ConfigurationException($"Database connection '{entity.Id}' names provider '{entity.Provider}'. Known: {string.Join(", ", PocDatabaseProviders.All)}.");
        if (entity.AgentRowLimit is < 1)
            throw new ConfigurationException($"Database connection '{entity.Id}' sets agent_row_limit {entity.AgentRowLimit}; it must be positive, because it bounds one answer's size in the model context.");
        raw.Provider = provider;
        raw.AgentRowLimit = entity.AgentRowLimit;
        if (entity.Slice is { } slice) raw.Slice = [.. slice.Select(t => Table(entity.Id, t, slice))];
    }

    private static RawConnectionSliceTable Table(string id, ConnectionSliceTable table, IReadOnlyList<ConnectionSliceTable> slice)
    {
        var name = table.Name?.Trim() ?? string.Empty;
        if (name.Length == 0) throw new ConfigurationException($"Database connection '{id}' lists a table without a name.");
        if (slice.Count(t => string.Equals(t.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)) > 1)
            throw new ConfigurationException($"Database connection '{id}' lists table '{name}' twice.");
        var columns = Names(table.Columns);
        if (columns.Count == 0) throw new ConfigurationException($"Database connection '{id}' lists table '{name}' without a column.");
        var masked = Names(table.Masked ?? []);
        if (masked.FirstOrDefault(m => !columns.Contains(m, StringComparer.OrdinalIgnoreCase)) is { } stray)
            throw new ConfigurationException($"Database connection '{id}' masks '{name}.{stray}', which is not one of the table's columns.");
        return new RawConnectionSliceTable { Name = name, Columns = columns, Masked = masked };
    }

    private static List<string> Names(IEnumerable<string> names) =>
        [.. names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];
}
