namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534j: a project's <c>preview:</c> block — the PoC target its ticket branches are previewed on, the repository
/// of the project they are read from (empty: its first), and the folder holding TEMPLATE_VERSION (empty: the repository's
/// root). Absent: the project's tickets have no preview. <see cref="Problems"/> names what the load and the studio refuse.
/// </summary>
public sealed record ProjectPreviewConfig
{
    public const string Key = "preview";

    public string Target { get; set; } = string.Empty;

    public string? Repo { get; set; }

    public string? Folder { get; set; }

    /// <summary>The folder without its outer slashes; empty for the root.</summary>
    public string FolderPath => (Folder ?? string.Empty).Trim().Trim('/');

    /// <summary>The repository the previews read: the one named, else the first of <paramref name="repos"/>.</summary>
    public string? RepoOf(IReadOnlyList<string> repos)
    {
        ArgumentNullException.ThrowIfNull(repos);
        return string.IsNullOrWhiteSpace(Repo) ? repos.FirstOrDefault() : Repo.Trim();
    }

    /// <summary>What is wrong with the block for a project of <paramref name="project"/> holding <paramref name="repos"/>.</summary>
    public IReadOnlyList<string> Problems(string project, IReadOnlyList<string> repos)
    {
        ArgumentNullException.ThrowIfNull(repos);
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(Target))
            problems.Add($"Project '{project}': {Key}.target is empty; a ticket preview runs on a PoC target (pocs.targets)");
        if (!string.IsNullOrWhiteSpace(Repo) && !repos.Contains(Repo.Trim(), StringComparer.OrdinalIgnoreCase))
            problems.Add($"Project '{project}': {Key}.repo '{Repo}' is not one of the project's repos ({string.Join(", ", repos)})");
        if (FolderPath.Split('/').Any(part => part is ".." or "."))
            problems.Add($"Project '{project}': {Key}.folder '{Folder}' must be a folder inside the repository, without '.' or '..'");
        return problems;
    }
}
