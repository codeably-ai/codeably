using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-20-7534b: who may give a connection to a PoC or a project — its owner, or a holder of connections.write.
/// The rule reads only the names a write ADDS: a list kept as it was, or shortened, never needs the owner, so a project
/// member can remove a connection or keep one somebody else gave. A name the catalog does not hold is the referential
/// validator's refusal, not this one's. Otherwise connections.assign alone would grant read of every owner's data.
/// </summary>
public static class ConnectionOwnerRule
{
    public const string WritePermission = "connections.write";

    /// <summary>The added names whose connection the <paramref name="principal"/> does not own.</summary>
    public static IReadOnlyList<string> NotOwned(
        IReadOnlyList<McpServerEntity> catalog, string principal, IEnumerable<string> before, IEnumerable<string> after)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var kept = before.ToHashSet(ConfigNames.Comparer);
        return [.. after.Where(name => !kept.Contains(name)).Distinct(ConfigNames.Comparer)
            .Where(name => catalog.FirstOrDefault(c => ConfigNames.AreSame(c.Id, name)) is { } connection
                && connection.Owner?.Principal != principal)];
    }

    /// <summary>The refusal naming the connections, or null when the caller may make this change.</summary>
    public static string? Refusal(
        IReadOnlyList<McpServerEntity> catalog, string principal, bool mayWriteConnections, IEnumerable<string> before, IEnumerable<string> after)
    {
        if (mayWriteConnections) return null;
        var foreign = NotOwned(catalog, principal, before, after);
        return foreign.Count == 0 ? null
            : $"Only a connection's owner, or someone holding {WritePermission}, gives it to a PoC or a project; "
              + $"{string.Join(", ", foreign.Select(n => $"'{n}'"))} belong to someone else. Nothing was changed.";
    }
}
