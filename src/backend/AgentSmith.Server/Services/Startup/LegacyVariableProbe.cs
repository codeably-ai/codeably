using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Server.Contracts;

namespace AgentSmith.Server.Services.Startup;

/// <summary>
/// 2026-12-08-6bf4: an AGENTSMITH_* variable is no longer read (2026-12-02-01f0b), and one left behind in a .env or a
/// manifest silently turns a setting off — sign-in among them. Each one set is named with its CODEABLY_* name, in one
/// warning line and one advisory finding. Nothing is refused: a leftover can be harmless.
/// </summary>
public sealed class LegacyVariableProbe(ILogger<LegacyVariableProbe> logger, Func<IEnumerable<string>>? names = null)
    : IStartupProbe
{
    private const string OldPrefix = "AGENTSMITH_";

    public string Subsystem => StartupSubsystems.ConfigFile;

    public Task<IReadOnlyList<StartupFinding>> ProbeAsync(CancellationToken cancellationToken)
    {
        var renames = (names ?? ProcessNames)()
            .Where(name => name.StartsWith(OldPrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name => $"{name} -> {ProductEnvironment.Prefix}{name[OldPrefix.Length..]}")
            .ToList();
        if (renames.Count == 0) return Task.FromResult<IReadOnlyList<StartupFinding>>([]);
        var list = string.Join(", ", renames);
        logger.LogWarning("These variables have old names and are ignored; rename them: {Renames}", list);
        return Task.FromResult<IReadOnlyList<StartupFinding>>([new StartupFinding(
            StartupSubsystems.ConfigFile, StartupFindingSeverity.Advisory,
            $"These environment variables have old names and are ignored, so what they set is not in effect: {list}. "
            + "Rename them and restart.",
            Field: OldPrefix + "*")]);
    }

    private static IEnumerable<string> ProcessNames() =>
        Environment.GetEnvironmentVariables().Keys.Cast<object>().Select(key => key.ToString() ?? string.Empty);
}
