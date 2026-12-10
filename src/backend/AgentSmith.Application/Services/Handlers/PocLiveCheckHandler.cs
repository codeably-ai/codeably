using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Live;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-10-0e50b: the step after a PoC run's rollout follow — once the revision rolled out (healthy, or committed and not
/// followed), <see cref="PocLiveCheck"/> GETs its live address: whether it answers without sign-in, and which of the known
/// exposure paths serve a file of their own. The notes are recorded as the revision's live scan stage. It never blocks
/// and never fails the run: a PoC that is not reachable from the server, or a rollout that did not settle, ends it green
/// with the reason. Each request waits at most pocs.rollout.poll_seconds.
/// </summary>
public sealed class PocLiveCheckHandler(
    IPocGitOpsStore pocs, IPocScanStore scans, PocsConfigSource config, PocLiveCheck check, TimeProvider clock,
    ILogger<PocLiveCheckHandler> logger)
    : ICommandHandler<PocLiveCheckContext>
{
    public async Task<CommandResult> ExecuteAsync(PocLiveCheckContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"Nothing to check: {settled}.");
        if (context.Seeds.PocId is not { } pocId || await pocs.ReadAsync(pocId, cancellationToken) is not { Revision: { } revision } poc)
            return CommandResult.Ok("The live check is skipped: the run names no PoC with a deployed revision.");
        var all = config.Current();
        var target = all.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
        var subject = await scans.ReadAsync(pocId, revision, cancellationToken);
        if (!PocRolloutStates.IsDeployed(subject?.RolloutState))
            return CommandResult.Ok($"The live check is skipped: revision {revision} of '{poc.Name}' did not roll out ({subject?.RolloutState ?? "no outcome"}).");
        if (Origin(subject!.LiveUrl, target?.HostOf(poc.Address)) is not { } origin)
            return CommandResult.Ok($"The live check is skipped: '{poc.Name}' has no address on target '{poc.Target}'.");
        var result = await check.RunAsync(origin, TimeSpan.FromSeconds(all.Rollout.PollSeconds), cancellationToken);
        if (!result.Reached)
        {
            logger.LogInformation("The live check of PoC {PocId} got no answer from {Origin}: {Reason}", pocId, origin, result.Root.Said);
            return CommandResult.Ok($"The live check is degraded: {origin} gave no answer to the server ({result.Root.Said}); nothing was recorded.");
        }
        await scans.RecordLiveAsync(new PocLiveOutcome(pocId, revision, result.Verdict().ToJson(), clock.GetUtcNow()), cancellationToken);
        return CommandResult.Ok(result.Sentence());
    }

    private static Uri? Origin(string? liveUrl, string? host)
    {
        if (!string.IsNullOrWhiteSpace(liveUrl) && Uri.TryCreate(liveUrl, UriKind.Absolute, out var live)) return live;
        return string.IsNullOrWhiteSpace(host) ? null : new Uri($"https://{host}");
    }
}
