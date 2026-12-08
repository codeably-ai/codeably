using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: what a personal token's scope lets it reach — the built-in role bundles, read from
/// <see cref="BuiltInRoles"/> rather than listed again. read is the reader bundle (no dialog.write, so no
/// conversation), act the operator bundle, admin the whole catalog. A scope only NARROWS: it is intersected with what
/// the owner holds, never added to it.
/// 2026-12-07-a771a: assist is the operator bundle plus admin.assistant — what a chat link carries. Through the admin
/// assistant it reaches what that conversation reads (read_config, read_config_entity, read_secrets: names and metadata,
/// never values) and the configuration an approved proposal applies. It holds no secrets.write, access.write or
/// admin.repair, so secret values, the role mapping, repairs, archives and deleting a secret value stay out of reach.
/// </summary>
internal static class PersonalTokenScopes
{
    internal const string Read = "read";
    internal const string Act = "act";
    internal const string Admin = "admin";
    internal const string Assist = "assist";

    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [Read] = BuiltInRoles.All[BuiltInRoles.Reader],
            [Act] = BuiltInRoles.All[BuiltInRoles.Operator],
            [Admin] = BuiltInRoles.All[BuiltInRoles.Admin],
            [Assist] = [.. BuiltInRoles.All[BuiltInRoles.Operator], Permissions.AdminAssistant],
        };

    /// <summary>
    /// Global and per-project permissions narrowed alike — unchanged without a scope — so every enforcement site that
    /// asks <see cref="CallerIdentityResolver"/> narrows the same way.
    /// </summary>
    internal static (IReadOnlyList<string>, IReadOnlyDictionary<string, IReadOnlyList<string>>) Narrow(
        string? scope, IReadOnlyList<string> permissions, IReadOnlyDictionary<string, IReadOnlyList<string>> projects) =>
        scope is null ? (permissions, projects) : (Narrow(scope, permissions), Narrow(scope, projects));

    /// <summary>The held permissions this scope keeps — an unknown scope keeps none — and identity.read always.</summary>
    internal static IReadOnlyList<string> Narrow(string scope, IEnumerable<string> held)
    {
        var allowed = All.GetValueOrDefault(scope) ?? [];
        return [.. held.Where(p => allowed.Contains(p, StringComparer.Ordinal))
            .Append(Permissions.IdentityRead).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>The per-project permissions this scope keeps; a project left with nothing is dropped.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> Narrow(
        string scope, IReadOnlyDictionary<string, IReadOnlyList<string>> held)
    {
        var allowed = All.GetValueOrDefault(scope) ?? [];
        return held
            .Select(e => (e.Key, Kept: (IReadOnlyList<string>)[.. e.Value.Where(p => allowed.Contains(p, StringComparer.Ordinal))]))
            .Where(e => e.Kept.Count > 0)
            .ToDictionary(e => e.Key, e => e.Kept, ConfigNames.Comparer);
    }
}
