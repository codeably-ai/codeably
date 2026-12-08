using AgentSmith.Contracts.Constants;
using AgentSmith.Contracts.Naming;
using AgentSmith.Infrastructure.Core.Services.Configuration;

namespace AgentSmith.Server.Services.Startup;

/// <summary>What stands at the config path, as far as this process can tell before it reads anything.</summary>
public enum ConfigFileState
{
    Present,
    Missing,
    Directory,
    Unreachable,
}

/// <summary>
/// 2026-12-08-6bf4: the one reason <c>AgentSmith.Server.dll</c> does not start. Without its config file AND without the
/// environment naming a database or a sign-in authority, the server ran on an empty built-in SQLite database with
/// sign-in off and reported itself healthy, so that case now ends the process before anything is built, with one line
/// saying where the file was looked for and what stood there. The operator chose this over p0391a's "always start" for
/// this one case. A setup that carries persistence or auth in CODEABLY_* variables (2026-09-04-102b, p0503b) starts
/// without a file, as it always did. A file that is there but cannot be parsed stays the blocking finding
/// <c>BootstrapConfigReader</c> records. A run on the built-in defaults names an empty file.
/// </summary>
public static class ConfigFileRequirement
{
    /// <summary>EX_CONFIG from sysexits.h: a configuration error.</summary>
    public const int ExitCode = 78; // not a limit: a process exit status

    private const string OldName = "agentsmith.yml";

    private static readonly string[] AuthVariables =
    [
        AuthEnvironmentOverlay.AuthorityVar, AuthEnvironmentOverlay.AudienceVar, AuthEnvironmentOverlay.EnforceVar,
        AuthEnvironmentOverlay.RoleClaimVar, AuthEnvironmentOverlay.GroupClaimVar, AuthEnvironmentOverlay.NameClaimVar,
    ];

    /// <summary>
    /// Null when the file at <paramref name="path"/> is present, or when the environment configures the database (both
    /// persistence variables) or sign-in (any CODEABLY_AUTH_* variable the server reads); else the line that says why
    /// the process stops.
    /// </summary>
    /// <param name="namedBy">What named the path: "--config", "CONFIG_PATH", or null for the default.</param>
    public static string? Refusal(string path, string? namedBy, Func<string, ConfigFileState> inspect,
        Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(inspect);
        ArgumentNullException.ThrowIfNull(environment);
        var state = inspect(path);
        if (state == ConfigFileState.Present || EnvironmentConfigures(environment)) return null;
        var source = namedBy is null ? "the default path" : $"the path {namedBy} names";
        return $"codeably did not start: {What(state, path, source)} Mount the directory that holds "
            + $"{ProductConfigFile.Name} at {ProductConfigFile.ServerDirectory} (docker: -v, Kubernetes: the ConfigMap "
            + $"volume) or set {ProductConfigFile.PathVariable} to the file. With no file and neither "
            + $"{PersistenceEnvKeys.Provider} with {PersistenceEnvKeys.Connection} nor a CODEABLY_AUTH_* variable set, "
            + "the server would run on an empty built-in SQLite database with sign-in off; to run on those defaults on "
            + $"purpose, point {ProductConfigFile.PathVariable} at an empty file." + OldFileHint(path, inspect);
    }

    /// <summary>The refusal for this process: migrate mode's file when the arguments ask for it, else the server's.</summary>
    public static string? Refusal(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var (path, namedBy) = DatabaseMigrateMode.Matches(args) && DatabaseMigrateMode.GivenPath(args) is { } given
            ? (given, "--config")
            : (ProductConfigFile.ForServer(), Environment.GetEnvironmentVariable(ProductConfigFile.PathVariable) is { Length: > 0 }
                ? ProductConfigFile.PathVariable : null);
        return Refusal(path, namedBy, Inspect, Environment.GetEnvironmentVariable);
    }

    /// <summary>What stands at <paramref name="path"/> on this machine.</summary>
    public static ConfigFileState Inspect(string path)
    {
        if (File.Exists(path)) return ConfigFileState.Present;
        if (Directory.Exists(path)) return ConfigFileState.Directory;
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return ConfigFileState.Missing;
        try
        {
            Directory.EnumerateFileSystemEntries(directory).Any();
            return ConfigFileState.Missing;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return ConfigFileState.Unreachable;
        }
    }

    private static bool EnvironmentConfigures(Func<string, string?> environment) =>
        (Set(environment, PersistenceEnvKeys.Provider) && Set(environment, PersistenceEnvKeys.Connection))
        || AuthVariables.Any(name => Set(environment, name));

    private static bool Set(Func<string, string?> environment, string name) =>
        !string.IsNullOrWhiteSpace(environment(name));

    private static string What(ConfigFileState state, string path, string source) => state switch
    {
        ConfigFileState.Directory => $"'{path}' ({source}) is a directory, not a config file; docker creates one when "
            + "a single-file -v mount names a host file that does not exist.",
        ConfigFileState.Unreachable => $"the config file at '{path}' ({source}) cannot be reached: this process may "
            + $"not read the directory '{Path.GetDirectoryName(path)}'.",
        _ => $"there is no config file at '{path}' ({source}).",
    };

    private static string OldFileHint(string path, Func<string, ConfigFileState> inspect)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory) || inspect(Path.Combine(directory, OldName)) != ConfigFileState.Present)
            return string.Empty;
        return $" There is an {OldName} in {directory}: codeably reads only {ProductConfigFile.Name}, so rename it.";
    }
}
