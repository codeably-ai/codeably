using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: the last step of a wake — the PoC's folder at the branch head the render read, pushed whole into the
/// woken preview (<see cref="PocPreviewSync"/>), replacing what it holds. A push that fails leaves the preview up and
/// unsynced, so the next push sends the whole folder, and fails the step with the reason. After a review of PR #1132: a
/// chat turn writes its branch before it pushes its diff, so once this push landed the head is read again — a head that
/// moved meanwhile is pushed whole too, and this wake never leaves the preview older than a turn's push.
/// <para>2026-12-10-0bcea: the folder is the one the render read (no second sandbox); the head is asked of the host
/// (<see cref="PocBranchHead"/>), and only a moved head reads the branch again. A dev server that builds after its answer
/// is waited for; the preview turns awake only once its app answers.</para>
/// </summary>
public sealed class PocPreviewSyncHandler(
    PocPreviewRun run, IPocBranchFiles branches, PocPreviewSync sync, PocsConfigSource config, PocBranchHead heads,
    IPocPreviewStore store) : ICommandHandler<PocPreviewSyncContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewSyncContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan?.HeadSha is not { } head)
            return CommandResult.Fail($"The preview of '{poc.Name}' is not synced: PocPreviewRender named no branch head.");
        var limits = config.Current().Archive;
        var read = plan.Files.Count > 0
            ? new PocBranchRead(plan.Files, head, null, null)
            : await branches.ReadAsync(new PocBranchRevision(target.Name, poc.Branch, poc.Folder, head, null, poc.SourceRepo), limits, cancellationToken);
        for (var round = 1; ; round++)
        {
            if ((read.Failure ?? read.Refusal?.Reason) is { } unread) return CommandResult.Fail($"The preview of '{poc.Name}' is not synced: {unread}.");
            var pushed = await sync.PushAllAsync(poc, read.Files, cancellationToken);
            if (!pushed.Pushed) return CommandResult.Fail(pushed.Sentence);
            if (round == HeadRounds || await MovedAsync(target.Name, poc, read.CommitSha, limits, cancellationToken) is not { } moved)
                return await ReadyAsync(poc, pushed, cancellationToken);
            read = moved;
        }
    }

    // The head now, read whole only when it moved; null when it did not (or is gone).
    private async Task<PocBranchRead?> MovedAsync(string target, PocPreviewSubject poc, string? pushedSha, PocArchiveLimits limits, CancellationToken ct)
    {
        var (known, sha) = await heads.ReadAsync(target, poc.Branch, poc.Folder, ct, poc.SourceRepo);
        if (known)
            return sha is null || sha == pushedSha ? null
                : await branches.ReadAsync(new PocBranchRevision(target, poc.Branch, poc.Folder, sha, null, poc.SourceRepo), limits, ct);
        var now = await branches.HeadAsync(new PocBranchRevision(target, poc.Branch, poc.Folder, null, null, poc.SourceRepo), limits, ct);
        return now.CommitSha is null || now.CommitSha == pushedSha ? null : now;
    }

    private async Task<CommandResult> ReadyAsync(PocPreviewSubject poc, PocPreviewSyncResult pushed, CancellationToken ct)
    {
        var ready = pushed.Building ? await sync.WaitReadyAsync(poc, ct) : pushed;
        if (!ready.Pushed) return CommandResult.Fail(ready.Sentence);
        await store.RecordAsync(poc.Id, PocPreviewStates.Awake, null, ct);
        await store.TouchAsync(poc.Id, ct);
        return CommandResult.Ok(pushed.Building ? $"{pushed.Sentence} {ready.Sentence}" : pushed.Sentence);
    }

    private const int HeadRounds = 3; // not a limit: how often a wake follows a head that keeps moving; a later turn pushes its own diff
}
