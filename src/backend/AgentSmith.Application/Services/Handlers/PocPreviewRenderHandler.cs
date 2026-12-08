using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: the first step of a preview run — plans it (<see cref="PocPreviewPlanner"/>): a wake one replica of
/// the dev image of the branch's template version, a sleep zero replicas of the version the preview last ran. A sleep of a
/// preview nothing was ever committed for records it asleep and settles the run. A refused wake leaves the preview failed.
/// </summary>
public sealed class PocPreviewRenderHandler(
    PocPreviewRun run, PocPreviewPlanner planner, IPocPreviewStore store, PocsConfigSource config, PocPreviewFailure failure)
    : ICommandHandler<PocPreviewRenderContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewRenderContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (PocPreviewRun.Removes(context.Pipeline)) // 2026-12-07-77d3f: PocPreviewCommit deletes the preview's file
            return CommandResult.Ok("A draft's removal renders no preview; its file is deleted by the next step.");
        var wakes = PocPreviewRun.Wakes(context.Pipeline);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null) return CommandResult.Fail(refused!);
        if (target is null) return await failure.FailAsync(poc.PocId, wakes, refused!, cancellationToken);
        if (!wakes && poc.PreviewTemplateVersion is null) return await SettleAsync(context, poc, cancellationToken);
        var origin = context.Pipeline.TryGet<string>(ContextKeys.PocPreviewOrigin, out var asked) ? asked : poc.PreviewOrigin;
        var (plan, unplanned) = wakes
            ? await planner.WakeAsync(poc, target, config.Current().Archive, origin, cancellationToken)
            : await planner.SleepAsync(poc, target, poc.PreviewTemplateVersion!, cancellationToken);
        if (plan is null) return await failure.FailAsync(poc.PocId, wakes, $"The preview of '{poc.Name}' cannot be rendered: {unplanned}.", cancellationToken);
        context.Pipeline.Set(ContextKeys.PocPreviewPlan, plan);
        return CommandResult.Ok($"The preview of '{poc.Name}' renders {plan.Replicas} replica(s) of template {plan.TemplateVersion}'s dev image "
            + $"at {plan.Host} in {plan.Namespace}" + (plan.HeadSha is { } head ? $", from {head}." : "."));
    }

    private async Task<CommandResult> SettleAsync(PocPreviewRenderContext context, PocPreviewSubject poc, CancellationToken ct)
    {
        await store.RecordAsync(poc.PocId, PocPreviewStates.Asleep, null, ct);
        var said = $"no preview of '{poc.Name}' was ever committed, so it is recorded asleep";
        context.Pipeline.Set(ContextKeys.PocPreviewSettled, said);
        return CommandResult.Ok($"Nothing to put to sleep: {said}.");
    }
}
