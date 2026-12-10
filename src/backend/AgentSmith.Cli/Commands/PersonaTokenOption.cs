namespace AgentSmith.Cli.Commands;

/// <summary>
/// 2026-12-10-0e50c: --persona-token name=env:VAR or name=token — a persona the operator signed in elsewhere (an
/// identity provider's sign-in is theirs to perform) and hands over by its bearer token. The env form keeps the token
/// out of the process list and the shell history.
/// </summary>
internal static class PersonaTokenOption
{
    private const string EnvPrefix = "env:";

    /// <summary>The personas the values name, or the problem with the first value that names none.</summary>
    public static (Dictionary<string, string> Tokens, string? Problem) Parse(
        IEnumerable<string>? values, Func<string, string?> environment)
    {
        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values ?? [])
        {
            var split = value.IndexOf('=');
            if (split <= 0 || split == value.Length - 1)
                return (tokens, $"--persona-token '{Shown(value)}' must be name=env:VARIABLE or name=token");
            var (name, raw) = (value[..split].Trim(), value[(split + 1)..].Trim());
            var token = raw.StartsWith(EnvPrefix, StringComparison.Ordinal) ? environment(raw[EnvPrefix.Length..]) : raw;
            if (string.IsNullOrWhiteSpace(token))
                return (tokens, $"--persona-token {name}: the environment variable {raw[EnvPrefix.Length..]} is not set");
            tokens[name] = token;
        }
        return (tokens, null);
    }

    // The name only — a mistyped value may still hold a token.
    private static string Shown(string value) => value.Contains('=') ? value[..value.IndexOf('=')] + "=…" : "…";
}
