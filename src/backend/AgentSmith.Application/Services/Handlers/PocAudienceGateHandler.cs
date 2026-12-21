using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-20-7534e: in poc-deploy and poc-publish before GitOpsCommit — a PoC whose audience is outside its technical
/// connections' frames, or whose privacy notice is unconfirmed or confirmed for less than it now discloses, is refused,
/// naming what changed. A ZIP deploy (poc-deploy) never meets the Publish route's row rule, so the check lives in the run.
/// </summary>
public sealed class PocAudienceGateHandler(IPocAudienceStore store, IPocConnectionFrames connections)
    : ICommandHandler<PocAudienceGateContext>
{
    public async Task<CommandResult> ExecuteAsync(PocAudienceGateContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Seeds.PocId is not { } pocId || await store.ReadAsync(pocId, cancellationToken) is not { } audience)
            return CommandResult.Fail("A PoC run's audience step needs the PoC it was seeded with; none was found.");
        var frames = await connections.TechnicalAsync(pocId, cancellationToken);
        if (PocAudienceRule.WhyNot(audience, frames) is { } refused) return CommandResult.Fail(refused);
        return CommandResult.Ok(frames.Count == 0
            ? $"'{audience.Title}' shows no technical connection's data; its audience needs no frame or privacy notice."
            : $"'{audience.Title}' admits {audience.Members.Count} people inside its connections' frames; its privacy notice is confirmed.");
    }
}
