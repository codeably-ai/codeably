namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-17-f3a8a: the reserved label of the installation itself — the admin assistant's conversations and the
/// runs it starts are about agent-smith, not about one project, and carry this label where a project name goes. A
/// configured project may not take it, so the label never names two things.
/// 2026-12-08-1ff0: the label stays stored as it is; people never type it — chat reaches the admin conversation by
/// plain text through the front desk — and read <see cref="Label"/> instead.
/// </summary>
public static class InstallationScope
{
    public const string Name = "@agent-smith";

    /// <summary>Whether a project name is the installation's label.</summary>
    public static bool Is(string? name) => string.Equals(name, Name, StringComparison.Ordinal);

    /// <summary>2026-12-08-1ff0: the name a project is shown under — "codeably" for the installation, as the
    /// dashboard shows it.</summary>
    public static string Label(string project) => Is(project) ? "codeably" : project;
}
