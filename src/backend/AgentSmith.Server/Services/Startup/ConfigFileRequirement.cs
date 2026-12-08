using AgentSmith.Contracts.Naming;

namespace AgentSmith.Server.Services.Startup;

/// <summary>
/// 2026-12-08-6bf4: the one reason <c>AgentSmith.Server.dll</c> does not start. Without its config file the server ran
/// on an empty built-in SQLite database with sign-in off and reported itself healthy, so a missing file now ends the
/// process before anything is built, with one line saying where the file was looked for. The operator chose this
/// over p0391a's "always start" for this one case. Only existence is checked: a file that is there but cannot be read
/// stays the blocking finding <c>BootstrapConfigReader</c> records. A run on the built-in defaults names an empty file.
/// </summary>
public static class ConfigFileRequirement
{
    /// <summary>EX_CONFIG from sysexits.h: a configuration error.</summary>
    public const int ExitCode = 78; // not a limit: a process exit status

    private const string OldName = "agentsmith.yml";

    /// <summary>Null when the file at <paramref name="path"/> exists; else the line that says why the process stops.</summary>
    /// <param name="namedBy">What named the path: "--config", "CONFIG_PATH", or null for the default.</param>
    public static string? Refusal(string path, string? namedBy, Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(fileExists);
        if (fileExists(path)) return null;
        var source = namedBy is null ? "the default path" : $"the path {namedBy} names";
        return $"codeably did not start: there is no config file at '{path}' ({source}). Mount the directory that "
            + $"holds {ProductConfigFile.Name} at {ProductConfigFile.ServerDirectory} (docker: -v, Kubernetes: the "
            + $"ConfigMap volume) or set {ProductConfigFile.PathVariable} to the file. Without it the server would run "
            + "on an empty built-in SQLite database with sign-in off; to run on those defaults on purpose, point "
            + $"{ProductConfigFile.PathVariable} at an empty file." + OldFileHint(path, fileExists);
    }

    /// <summary>The refusal for this process: migrate mode's file when the arguments ask for it, else the server's.</summary>
    public static string? Refusal(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var (path, namedBy) = DatabaseMigrateMode.Matches(args) && DatabaseMigrateMode.GivenPath(args) is { } given
            ? (given, "--config")
            : (ProductConfigFile.ForServer(), Environment.GetEnvironmentVariable(ProductConfigFile.PathVariable) is { Length: > 0 }
                ? ProductConfigFile.PathVariable : null);
        return Refusal(path, namedBy, File.Exists);
    }

    private static string OldFileHint(string path, Func<string, bool> fileExists)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory) || !fileExists(Path.Combine(directory, OldName))) return string.Empty;
        return $" There is an {OldName} in {directory}: codeably reads only {ProductConfigFile.Name}, so rename it.";
    }
}
