using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534e on 2026-12-20-7534b: the technical connections a PoC was given, with the frame their owners set — what
/// its audience must stay inside and what its privacy notice discloses. A name the catalog no longer holds is skipped (a
/// delete of a held connection is refused, so that is a race at most). The disclosure names the type and the description,
/// and (2026-12-20-7534c) each slice table with its columns and those masked from agents. A scope per question, like the PoC stores: PoC runs that overlap
/// may share the scope they were started on, and one database context serves one operation at a time.
/// </summary>
internal sealed class PocConnectionFrames(IServiceScopeFactory scopes, IConfigStore store) : IPocConnectionFrames
{
    public async Task<IReadOnlyList<PocConnectionFrame>> TechnicalAsync(long pocId, CancellationToken ct)
    {
        var catalog = store.GetMcpServers();
        await using var scope = scopes.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<PocConnectionRepository>().AssignedAsync(pocId, ct))
            .Select(name => catalog.FirstOrDefault(c => ConfigNames.AreSame(c.Id, name)))
            .OfType<McpServerEntity>()
            .Where(c => c.Mode == ConnectionModes.Technical)
            .Select(c => new PocConnectionFrame(c.Id, c.Frame?.MaxPeople, c.Frame?.Note, Disclosure(c)))
            .ToList();
    }

    private static string Disclosure(McpServerEntity connection)
    {
        var kind = connection.Type == ConnectionTypes.Mail ? $"mail {connection.Mailbox}" : connection.Type; // 2026-12-21-09b1a: names the mailbox
        var head = string.IsNullOrWhiteSpace(connection.Description) ? kind : $"{kind}: {connection.Description}";
        return connection.Slice is { Count: > 0 } slice ? $"{head}; {string.Join("; ", slice.Select(Table))}" : head;
    }

    /// <summary>2026-12-20-7534c: a slice table as disclosed — its columns, and those masked from agents.</summary>
    private static string Table(ConnectionSliceTable table) =>
        $"{table.Name} ({string.Join(", ", table.Columns)})"
        + (table.Masked is { Count: > 0 } masked ? $", masked from agents: {string.Join(", ", masked)}" : string.Empty);
}
