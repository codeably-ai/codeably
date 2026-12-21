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
/// <para>2026-12-21-0b32: except one thing — a PoC that signs people in whose root does not answer 302 to
/// {dialogue.dashboard_url}/poc-sign-in has no guard in front of it: a block finding, Pocs.GuardState missing, and the step
/// fails. The redirect seen sets it verified. A root that gave no answer leaves it as it was.</para>
/// </summary>
public sealed class PocLiveCheckHandler(
    IPocGitOpsStore pocs, IPocScanStore scans, PocsConfigSource config, PocLiveCheck check, TimeProvider clock,
    ILogger<PocLiveCheckHandler> logger, Dialogue.DashboardAddress address)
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
        var signInPage = PocSignInModes.SignsIn(poc.SignInMode) ? $"{address.AddressOf(config.All().Dialogue)}/poc-sign-in" : null;
        await scans.RecordLiveAsync(new PocLiveOutcome(pocId, revision, result.Verdict(signInPage).ToJson(), clock.GetUtcNow()), cancellationToken);
        return signInPage is null ? CommandResult.Ok(result.Sentence()) : await GuardAsync(poc, origin, result, signInPage, cancellationToken);
    }

    // 2026-12-21-0b32: the guard's verdict — verified, or missing and the step fails.
    private async Task<CommandResult> GuardAsync(PocGitOpsSubject poc, Uri origin, PocLiveResult result, string signInPage, CancellationToken ct)
    {
        var guarded = result.RedirectsTo(signInPage);
        await pocs.RecordGuardStateAsync(poc.PocId, guarded ? PocGuardStates.Verified : PocGuardStates.Missing, ct);
        return guarded
            ? CommandResult.Ok($"{result.Sentence()} Its guard sends an anonymous caller to {signInPage}.")
            : CommandResult.Fail($"'{poc.Name}' signs people in, but {origin} does not send an anonymous caller to {signInPage} "
                + $"({result.Root.Said}): its guard is not running and the PoC is open. Run Install on target '{poc.Target}' and render it again, or stop it.");
    }

    private static Uri? Origin(string? liveUrl, string? host)
    {
        if (!string.IsNullOrWhiteSpace(liveUrl) && Uri.TryCreate(liveUrl, UriKind.Absolute, out var live)) return live;
        return string.IsNullOrWhiteSpace(host) ? null : new Uri($"https://{host}");
    }
}
