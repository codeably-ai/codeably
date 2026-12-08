using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Removal;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-02-765fb: the last step of a poc-remove run, after Argo CD pruned the deployment. First the PoC's secret values
/// (<see cref="PocSecretRemoval"/>) — a refusal fails the run and keeps the row, so a retry finds everything; then its
/// source branch (<see cref="PocSourceBranchDelete"/>, never failing: the folder lives only on that branch); then its
/// uploads, picture, audit, revisions, makers and row in one transaction (<see cref="IPocRemovalStore"/>). Its name and
/// address are free afterwards. 2026-12-07-77d3b: first of all, a PoC that kept data in its target's database loses its and
/// its preview's schema and login (<see cref="PocDatabaseRemoval"/>); a refusal fails the run before anything is deleted. Registry images are left to the registry's retention.
/// </summary>
public sealed class PocRemoveHandler(
    IPocGitOpsStore pocs, IPocRemovalStore removal, PocSecretRemoval secrets, PocsConfigSource config, PocTargetRepos repos,
    PocSourceBranchDelete branches, PocDatabaseRemoval databases, Pocs.Chat.PocChatRemoval chats, ILogger<PocRemoveHandler> logger) : ICommandHandler<PocRemoveContext>
{
    public async Task<CommandResult> ExecuteAsync(PocRemoveContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Seeds.PocId is not { } pocId || await pocs.ReadAsync(pocId, cancellationToken) is not { } poc)
            return CommandResult.Fail("A poc-remove run needs the PoC it was seeded with; none was found.");
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"{settled}; '{poc.Name}' stays."); // 2026-12-07-77d3f: a draft extended meanwhile
        var (schemas, notDropped) = await databases.DropAsync(pocId, cancellationToken); // 2026-12-07-77d3b
        if (notDropped is not null)
            return CommandResult.Fail($"'{poc.Name}' is not deleted: {notDropped}. Its data stays, so a retry can delete it.");
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        var (values, refused) = await secrets.DeleteAsync(pocId, runId, cancellationToken);
        if (refused is not null)
            return CommandResult.Fail($"'{poc.Name}' is not deleted: {refused}. Its data stays, so a retry can delete it.");
        var branch = await BranchAsync(poc, cancellationToken);
        var conversations = await chats.RemoveAsync(pocId, cancellationToken); // 2026-12-07-77d3f
        await removal.RemoveAsync(pocId, cancellationToken);
        logger.LogInformation("PoC {PocId} ({Name}) is deleted with its data", pocId, poc.Name);
        return CommandResult.Ok($"'{poc.Name}' is deleted: {values} secret value(s), its uploads, picture, audit, revisions and row. "
            + $"{branch}{(schemas is null ? string.Empty : " " + schemas)}{conversations} Its name and address are free.");
    }

    private async Task<string> BranchAsync(PocGitOpsSubject poc, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(poc.Branch)) return "It has no source branch.";
        var all = config.All();
        var target = all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
        if (target is null) return $"Its source branch {poc.Branch} stays: pocs.targets no longer holds '{poc.Target}'.";
        var (source, unresolved) = repos.Source(all, target);
        return source is null ? $"Its source branch {poc.Branch} stays: {unresolved}." : await branches.DeleteAsync(source, poc.Branch, poc.SourceSha, ct);
    }
}
