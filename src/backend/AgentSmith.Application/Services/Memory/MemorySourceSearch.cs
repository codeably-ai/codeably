using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Memory;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Memory;

/// <summary>
/// 2026-12-07-023db: searches one memory store for recall and heads each match with its standing. A store that
/// cannot be read answers with why, so the other stores searched beside it still answer.
/// </summary>
public sealed class MemorySourceSearch(MemoryStandingReader standings, ILogger? logger = null)
{
    public async Task<MemorySourceRead> SearchAsync(
        PipelineContext pipeline, MemorySource source, string query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        IReadOnlyList<MemoryEntry> found;
        try
        {
            found = await source.Store.SearchAsync(query, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger?.LogWarning(ex, "Memories of {Source} could not be read for recall", source.Label);
            return new MemorySourceRead(source.Label, [], ex.Message);
        }
        return found.Count == 0 ? new MemorySourceRead(source.Label, []) : await HeadAsync(pipeline, source, found, ct);
    }

    private async Task<MemorySourceRead> HeadAsync(
        PipelineContext pipeline, MemorySource source, IReadOnlyList<MemoryEntry> found, CancellationToken ct)
    {
        var record = source.IsProject
            ? await standings.OfKeyAsync(source.LedgerKey, source.Label, ct)
            : await standings.OfAsync(pipeline, source.Label, ct);
        var kept = source.Store is ProjectMemoryStore project
            ? (await project.RecordsAsync(ct)).ToDictionary(r => r.Slug, StringComparer.Ordinal)
            : null;
        return new MemorySourceRead(source.Label, [.. found.Select(entry => new MemoryRecallMatch(source.Label, entry,
            record.GetValueOrDefault(entry.Name) ?? MemoryStanding.None(entry.Name), kept?.GetValueOrDefault(entry.Name)))]);
    }
}
