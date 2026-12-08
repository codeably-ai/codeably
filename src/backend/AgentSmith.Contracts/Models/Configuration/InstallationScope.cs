namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-17-f3a8a: the reserved label of the installation itself — the admin assistant's conversations and the
/// runs it starts are about agent-smith, not about one project, and carry this label where a project name goes. A
/// configured project may not take it, so the label never names two things.
/// 2026-12-08-1ff0: the label stays stored as it is; people say <see cref="Word"/> in chat and read
/// <see cref="Label"/>, so nobody types or reads the raw value.
/// </summary>
public static class InstallationScope
{
    public const string Name = "@agent-smith";

    /// <summary>2026-12-08-1ff0: the word that opens the admin conversation from chat — <c>/spec admin</c>.</summary>
    public const string Word = "admin";

    /// <summary>Whether a project name is the installation's label.</summary>
    public static bool Is(string? name) => string.Equals(name, Name, StringComparison.Ordinal);

    /// <summary>2026-12-08-1ff0: a project a person named in chat — <see cref="Word"/>, in any case, is the
    /// installation, ahead of a project that carries the same name; anything else stays as written.</summary>
    public static string? FromWord(string? project) => IsWord(project) ? Name : project;

    /// <summary>2026-12-08-1ff0: whether a name is <see cref="Word"/>, in any case.</summary>
    public static bool IsWord(string? name) => string.Equals(name?.Trim(), Word, StringComparison.OrdinalIgnoreCase);

    /// <summary>2026-12-08-1ff0: the name a project is shown under — "codeably" for the installation, as the
    /// dashboard shows it.</summary>
    public static string Label(string project) => Is(project) ? "codeably" : project;
}
