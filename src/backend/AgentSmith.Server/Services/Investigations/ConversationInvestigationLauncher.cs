using System.Text.Json;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Init;
using AgentSmith.Server.Services.Lifecycle;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Investigations;

/// <summary>
/// 2026-12-20-7534h: starts a conversation's investigate run — InitRunLauncher's shape (admit, record, dispatch) with no
/// ticket. The conversation's slot (SpecDialogSessions.InvestigationRunId) is taken first by a compare-and-set from null,
/// so of two turns asking at once exactly one starts a run and the other answers its id; a launch the admission refuses
/// gives the slot back.
/// </summary>
public sealed class ConversationInvestigationLauncher(
    IServiceScopeFactory scopes, IConfigurationLoader configLoader, ServerContext server, IPipelineConfigResolver pipelines,
    TimeProvider clock, ILogger<ConversationInvestigationLauncher> logger) : IInvestigationLauncher
{
    public const string QueuedSummary = "starting — an investigation asked in a conversation";

    public async Task<string?> RunningAsync(string conversation, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await Sessions(scope, conversation).AsNoTracking().Select(s => s.InvestigationRunId).FirstOrDefaultAsync(ct);
    }

    public (string? AgentId, string? AgentProvider) AgentOf(string project)
    {
        if (Project(project) is not { } resolved) return (null, null);
        var pipeline = pipelines.Resolve(resolved, PipelinePresets.InvestigateName);
        return (pipeline.AgentName, string.IsNullOrWhiteSpace(pipeline.Agent.Type) ? null : pipeline.Agent.Type);
    }

    public async Task<InvestigationLaunch> LaunchAsync(InvestigationTurn turn, string question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (Project(turn.Project) is not { } project) return new(null, Refusal: $"project '{turn.Project}' is not configured.");
        if (project.Repos.Count == 0) return new(null, Refusal: $"project '{project.Name}' has no repository to read the code of.");
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        var poster = JsonSerializer.Serialize(new InvestigationPoster(turn.PosterId, turn.PosterName, turn.MayStartRuns));
        var claimed = await Sessions(scope, turn.Conversation).Where(s => s.InvestigationRunId == null)
            .ExecuteUpdateAsync(r => r.SetProperty(s => s.InvestigationRunId, runId).SetProperty(s => s.InvestigationPosterJson, poster), ct);
        if (claimed == 0)
            return await RunningAsync(turn.Conversation, ct) is { } running ? new(null, Running: running)
                : new(null, Refusal: "this conversation is not stored.");
        var decision = await services.GetRequiredService<InitRunAdmission>().TryAdmitAsync(
            project, PipelinePresets.InvestigateName, runId, ContextReadBranches.None, ct);
        if (!decision.Admitted)
        {
            await Sessions(scope, turn.Conversation).Where(s => s.InvestigationRunId == runId)
                .ExecuteUpdateAsync(r => r.SetProperty(s => s.InvestigationRunId, (string?)null), CancellationToken.None);
            return new(null, Refusal: decision.Reason);
        }
        await services.GetRequiredService<InitRunRepository>().CreateQueuedRunAsync(
            runId, project.Name, PipelinePresets.InvestigateName, [.. project.Repos.Select(r => r.Name)], QueuedSummary, ct);
        await services.GetRequiredService<QueuedRunDispatch>().DispatchAsync(Request(project.Name, runId, turn, question), ct);
        logger.LogInformation("Investigation of conversation {Conversation} started as run {RunId} by {Poster}",
            turn.Conversation, runId, turn.PosterId);
        return new(runId);
    }

    private static PipelineRequest Request(string project, string runId, InvestigationTurn turn, string question) => new(
        project, PipelinePresets.InvestigateName, TicketId: null, Headless: true, RunId: runId,
        Context: new Dictionary<string, object>
        {
            [ContextKeys.InvestigationQuestion] = question.Trim(),
            [ContextKeys.InvestigationConversation] = turn.Conversation,
            [ContextKeys.InvestigationPoster] = turn.PosterId,
            [ContextKeys.InvestigationPosterName] = turn.PosterName ?? turn.PosterId,
            [ContextKeys.InvestigationMayStartRuns] = turn.MayStartRuns,
        });

    private ResolvedProject? Project(string name) =>
        configLoader.LoadConfig(server.ConfigPath).Projects.TryGetValue(name, out var project) ? project : null;

    private static IQueryable<SpecDialogSession> Sessions(AsyncServiceScope scope, string conversation) =>
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<SpecDialogSession>().Where(s => s.SessionId == conversation);
}
