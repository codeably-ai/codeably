using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// 2026-12-20-7534j: a project's <c>preview:</c> block resolved — its repo (the first of the project's when unnamed) to the
/// name of the repository it resolves to, its folder without outer slashes. A block with a problem is an advisory finding
/// and is dropped: the project runs, its tickets have no preview.
/// </summary>
internal static class ProjectPreviewResolver
{
    public static ProjectPreviewConfig? Resolve(
        string project, RawProjectEntry raw, Func<RawRepoRef, string?> repoName, List<StartupFinding> findings)
    {
        if (raw.Preview is not { } preview) return null;
        var refs = raw.Repos.Select(r => r.Ref).ToList();
        var problems = preview.Problems(project, refs).ToList();
        var written = preview.RepoOf(refs);
        var name = raw.Repos.FirstOrDefault(r => string.Equals(r.Ref, written, StringComparison.OrdinalIgnoreCase)) is { } entry
            ? repoName(entry) : null;
        if (problems.Count == 0 && name is null)
            problems.Add($"Project '{project}': {ProjectPreviewConfig.Key}.repo '{written}' does not name one repository");
        foreach (var problem in problems)
            findings.Add(new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory, problem, project,
                Field: ProjectPreviewConfig.Key));
        return problems.Count > 0 ? null : preview with { Target = preview.Target.Trim(), Repo = name, Folder = preview.FolderPath };
    }
}
