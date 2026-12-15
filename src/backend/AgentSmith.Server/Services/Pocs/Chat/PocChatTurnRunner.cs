using AgentSmith.Contracts.Providers;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: one turn of a PoC conversation — the spec-dialog turn's plumbing (question pump, reading and activity
/// flows, thread store, gate, ending) around preset poc-build. Its one sandbox entry is the conversation's build sandbox
/// (<see cref="PocBuildTurnSandbox"/>), opened by the PocBuildCheckout step and kept for the next turn when this one ends.
/// 2026-12-14-666cc: the turn carries the sketch the person last accepted, so the prompt names it.
/// </summary>
public sealed class PocChatTurnRunner(
    SpecDialogTurnScope turnScope, ServerContext serverContext, ExecutePipelineUseCase pipelineUseCase,
    SpecDialogTurnImages images, SpecDialogQuestionPump questionPump, SpecDialogPendingQuestions pendingQuestions,
    SpecDialogTurnGate gate, DashboardReadingChannel reading, DashboardActivityChannel activity, SpecDialogTurnMaterial material,
    SpecDialogThreadStore threads, SpecDialogTurnEnding ending, SpecDialogTurnRunLink runLink, SpecDialogThreadWriteLink threadWrites,
    SpecDialogOperatorInbox inbox)
{
    private static readonly IReadOnlyDictionary<string, ISourceScopeSandbox> NoTemplates = new Dictionary<string, ISourceScopeSandbox>();

    public async Task<SpecDialogTurnResult> RunAsync(
        ConversationState state, TurnPoster poster, SpecDialogReplySlot slot, CancellationToken cancellationToken)
    {
        var project = turnScope.Project(state.Project);
        await using var turn = new PocBuildTurn(state.JobId, poster.Id, state.PocId) { Sketch = AcceptedSketch(state.Transcript) };
        var request = new PipelineRequest(ProjectName: state.Project, PipelineName: PipelinePresets.PocBuildName, Headless: true,
            Context: await SeedsAsync(state, poster, slot, project, turn, cancellationToken));
        using var pumpCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pump = await questionPump.StartAsync(state, pumpCts.Token);
        using var observing = reading.Observe(state);
        using var linking = runLink.Observe(state);
        var writing = threadWrites.Observe(state, project.Agent, ModelRoleUses.PocBuildTurn.Role, slot.Thread);
        var computing = gate.Begin(state.JobId);
        try
        {
            using var reporting = activity.Observe(state, computing);
            var result = await pipelineUseCase.ExecuteAsync(request, serverContext.ConfigPath, cancellationToken);
            return await ending.OfAsync(state, slot, project, NoTemplates, result, cancellationToken);
        }
        finally
        {
            await writing.CloseAsync();
            gate.Finish(state.JobId, computing);
            pumpCts.Cancel();
            await pump;
            pendingQuestions.Clear(state.JobId);
        }
    }

    /// <summary>2026-12-14-666cc: the sketch Build it like this named — the acceptance right before the message this turn
    /// answers; null otherwise, so an acceptance whose message never followed, or one already built, is not built again.</summary>
    internal static PocBuildSketch? AcceptedSketch(IReadOnlyList<TranscriptTurn> transcript) =>
        transcript.Count >= 2 && transcript[^1].Role == TranscriptRole.User
            && transcript[^2] is { Kind: SpecDialogTurnKind.MockRatified, Mock: { } mock }
            ? new PocBuildSketch(mock.SpecId, mock.Version) : null;

    private async Task<Dictionary<string, object>> SeedsAsync(
        ConversationState state, TurnPoster poster, SpecDialogReplySlot slot, ResolvedProject project, PocBuildTurn turn, CancellationToken ct)
    {
        var place = new RepoConnection { Name = PocBuildTurnSandbox.Name, DefaultBranch = "main" };
        var sandboxes = new Dictionary<string, ISandbox>(StringComparer.Ordinal) { [place.Name] = new PocBuildTurnSandbox(turn) };
        var seeds = SpecDialogTurnSeeds.Build(state, [place], sandboxes, slot, await images.OfAsync(state.JobId, ct),
            await material.OfAsync(state.JobId, ct), project: project, thread: await threads.LoadAsync(state, project.Agent, ModelRoleUses.PocBuildTurn.Role, ct),
            poster: poster, messages: inbox.For(state.JobId, poster, slot.Thread));
        seeds[ContextKeys.PocBuildTurn] = turn;
        return seeds;
    }
}
