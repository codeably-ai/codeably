using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: the last step of a wake — the PoC's folder at the branch head the render read, pushed whole into the
/// woken preview (<see cref="PocPreviewSync"/>), replacing what it holds. A push that fails leaves the preview up and
/// unsynced, so the next push sends the whole folder, and fails the step with the reason. After a review of PR #1132: a
/// chat turn writes its branch before it pushes its diff, so once this push landed the head is read again — a head that
/// moved meanwhile is pushed whole too, and this wake never leaves the preview older than a turn's push.
/// </summary>
public sealed class PocPreviewSyncHandler(
    PocPreviewRun run, IPocBranchFiles branches, PocPreviewSync sync, PocsConfigSource config) : ICommandHandler<PocPreviewSyncContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewSyncContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan?.HeadSha is not { } head)
            return CommandResult.Fail($"The preview of '{poc.Name}' is not synced: PocPreviewRender named no branch head.");
        var limits = config.Current().Archive;
        var read = await branches.ReadAsync(new PocBranchRevision(target.Name, poc.Branch, poc.Folder, head, null), limits, cancellationToken);
        for (var round = 1; ; round++)
        {
            if ((read.Failure ?? read.Refusal?.Reason) is { } unread) return CommandResult.Fail($"The preview of '{poc.Name}' is not synced: {unread}.");
            var pushed = await sync.PushAllAsync(poc, read.Files, cancellationToken);
            if (!pushed.Pushed) return CommandResult.Fail(pushed.Sentence);
            var now = await branches.HeadAsync(new PocBranchRevision(target.Name, poc.Branch, poc.Folder, null, null), limits, cancellationToken);
            if (now.CommitSha is null || now.CommitSha == read.CommitSha || round == HeadRounds) return CommandResult.Ok(pushed.Sentence);
            read = now;
        }
    }

    private const int HeadRounds = 3; // not a limit: how often a wake follows a head that keeps moving; a later turn pushes its own diff
}
