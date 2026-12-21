using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: a connection a PoC holds is not deleted — the PoC is not a config entity, so no config edge keeps
/// it, and every deleting writer (studio, assistant, revert, import) asks this first. The refusal names the PoCs.
/// </summary>
public sealed class ConnectionHoldRefusal(PocConnectionRepository pocs)
{
    public async Task<string?> RefusalAsync(IEnumerable<string> deleted, CancellationToken ct)
    {
        foreach (var connection in deleted)
        {
            var holders = await pocs.HoldersAsync(connection, ct);
            if (holders.Count > 0)
                return $"The connection '{connection}' is given to the PoC(s) {string.Join(", ", holders.Select(t => $"'{t}'"))}; "
                    + "take it from them first. Nothing was deleted.";
        }
        return null;
    }
}
