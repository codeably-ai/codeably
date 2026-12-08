using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// 2026-11-17-f3a8a: a project name may not start with '@'. The installation's own conversation and runs carry
/// '<see cref="InstallationScope.Name"/>' where a project name goes, so a project named like it would be read as the
/// installation — and admitted only to whoever may see the installation.
/// 2026-12-08-1ff0: a project named like <see cref="InstallationScope.Word"/> is advisory — chat opens the admin
/// conversation on that word, so the project is out of chat's reach by name.
/// </summary>
public static class ProjectNameConfigValidator
{
    public static IEnumerable<StartupFinding> Findings(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var reserved = config.Projects.Keys.Where(name => name.StartsWith('@')).Select(name => new StartupFinding(
            StartupSubsystems.Configuration, StartupFindingSeverity.Blocking,
            $"Project '{name}': a project name may not start with '@' — '{InstallationScope.Name}' names the "
            + "installation itself.", Project: name, Field: "projects"));
        var word = config.Projects.Keys.Where(InstallationScope.IsWord).Select(name =>
            new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory,
                $"Project '{name}': chat reads '/spec {InstallationScope.Word}' as the codeably admin conversation, so this "
                + "project cannot be opened from chat by its name. Rename it to reach it from Slack or Teams.",
                Project: name, Field: "projects"));
        return reserved.Concat(word);
    }
}
