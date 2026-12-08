using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Publish;

/// <summary>
/// 2026-12-07-77d3c: Publish — the PoC's next revision from a commit on its own branch. Another person's PoC answers the
/// empty 404 (PocActAccess.MayAct); <see cref="PocPublishRule"/> refuses what the rows decide; a run under way answers
/// 409 naming it. The different-app question is not asked: the PoC's own conversation wrote the commit. An admitted
/// branch revision is written — numbered after every revision before it, uploads included — and poc-publish queued
/// through the PoC's run gate; a lost claim deletes the revision, so no number is burned. Publishes are serialised
/// within the process, as imports are.
/// </summary>
internal sealed class PocPublishLauncher(
    PocRepository pocs, PocScanRepository revisions, PocImportRepository imports, PocActAccess access, Lifetime.PocExpiry expiry,
    PocRunGate gate)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<(PocPublishAnswer? Answer, PocRefusal? Refusal)> PublishAsync(
        ClaimsPrincipal user, long pocId, PocPublishRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await pocs.FindAsync(pocId, ct) is not { } poc || !access.MayAct(user, poc)) return (null, PocRefusal.NotFound);
        var running = poc.Revision is { } number && await revisions.RowAsync(poc.Id, number, ct) is { } row ? row.Row.CommitSha : null;
        if (PocPublishRule.WhyNot(poc, request, expiry.Subject(poc).ExpiredOn, running) is { } refused) return (null, refused);
        if (await gate.LiveRunAsync(poc, ct) is { } live) return (null, PocImportRefusals.InProgress(poc, live));
        await Gate.WaitAsync(ct);
        try
        {
            var actor = SpecDialogOwnership.PrincipalOf(user);
            var revision = await imports.AddBranchRevisionAsync(poc.Id, request.Commit?.Trim().ToLowerInvariant() is { Length: > 0 } c ? c : null, actor, ct);
            var (runId, heldBy) = await gate.QueueDeployAsync(poc, revision, actor, ct);
            if (runId is not null) return (new PocPublishAnswer(poc.Id, revision.Number, runId), null);
            await imports.DeleteUnclaimedRevisionAsync(revision.Id, ct);
            return (null, PocImportRefusals.InProgress(poc, heldBy));
        }
        finally { Gate.Release(); }
    }
}
