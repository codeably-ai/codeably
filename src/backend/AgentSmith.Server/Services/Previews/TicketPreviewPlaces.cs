using AgentSmith.Application.Services;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Previews;

/// <summary>
/// 2026-12-20-7534j: where a ticket's branch preview lives — the project's preview block (none: the ticket has no preview,
/// an empty 404), its target as pocs.targets holds it now, the ticket's work branch codeably/&lt;ticket&gt; in the block's
/// repository, and the key <see cref="PreviewBranchKeys"/> makes. <see cref="BranchRefusalAsync"/> asks the host whether
/// that branch exists; a host that cannot say lets the wake read it, and the wake fails naming it.
/// </summary>
internal sealed class TicketPreviewPlaces(TicketProjects projects, ISourceProviderFactory sources, ILogger<TicketPreviewPlaces> logger)
{
    public (BranchPreviewPlace? Place, PocRefusal? Refusal) Of(string project, string ticketId)
    {
        if (projects.Of(project) is not { Preview: { } preview }) return (null, PocRefusal.NotFound);
        if (!projects.Config().Pocs.Targets.Any(t => string.Equals(t.Name, preview.Target, StringComparison.OrdinalIgnoreCase)))
            return (null, PocRefusal.Conflict($"Project '{project}' previews on the target '{preview.Target}' ({ProjectPreviewConfig.Key}.target), "
                + "which pocs.targets does not hold."));
        var branch = TicketBranchNamer.Compose(new TicketId(ticketId)).Value;
        return (new BranchPreviewPlace(project, ticketId, branch, preview.Repo!, preview.FolderPath, preview.Target,
            PreviewBranchKeys.For(project, ticketId)), null);
    }

    /// <summary>Why the branch of <paramref name="place"/> cannot be previewed: it does not exist on its host; null when it
    /// does or the host cannot say.</summary>
    public async Task<PocRefusal?> BranchRefusalAsync(BranchPreviewPlace place, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (projects.Of(place.Project)?.Repos.FirstOrDefault(r => string.Equals(r.Name, place.Repo, StringComparison.OrdinalIgnoreCase)) is not { } repo)
            return PocRefusal.Conflict($"Project '{place.Project}' no longer holds the repository '{place.Repo}' its previews read.");
        try
        {
            return sources.Create(repo) is IBranchHeadReader heads && await heads.GetBranchHeadAsync(new BranchName(place.Branch), ct) is null
                ? PocRefusal.Conflict($"The branch {place.Branch} does not exist in {repo.Name}; the ticket's preview shows that branch once a run has pushed it.")
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogInformation(ex, "Whether {Branch} exists in {Repo} could not be asked; the wake reads it", place.Branch, repo.Name);
            return null;
        }
    }
}
