using System.ComponentModel;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>
/// 2026-12-20-7534h: investigate(question) on every design-partner and steward turn — a design turn's tool set is fixed, so
/// it is offered always and says why when it cannot act: the poster lacks runs.control, or no connection would answer the
/// investigate run's agent. One investigation per conversation: while one is out, it answers that run's id.
/// </summary>
public sealed class InvestigateToolHost(IInvestigationLauncher? launcher, ConnectionSelection selection, InvestigationTurn? turn)
{
    public const string Name = "investigate";

    public const string Unavailable = "Not started: this conversation cannot start an investigation here.";

    public AIFunction Tool() => AIFunctionFactory.Create(InvestigateAsync, Name,
        "Starts an investigation run when the person asks to look into a failure ('look at the logs for the 500s'). It reads "
        + "the project's connections and code; its finding comes back here as a message. Answers the run id or why not.");

    public async Task<string> InvestigateAsync(
        [Description("What to find out, in the person's words.")] string question,
        CancellationToken cancellationToken = default)
    {
        if (launcher is null || turn is null) return Unavailable;
        if (await launcher.RunningAsync(turn.Conversation, cancellationToken) is { } running) return Running(running);
        if (!turn.MayStartRuns) return MergedDialogTools.PosterMayNot;
        var (agentId, provider) = launcher.AgentOf(turn.Project);
        var choice = selection.Select(turn.Project, agentId, provider);
        if (choice.Mounted.Count == 0)
            return $"Not started: no connection of project '{turn.Project}' would answer an investigation by agent '{agentId ?? provider}'. "
                + (choice.Skipped.Count > 0 ? string.Join(" ", choice.Skipped)
                    : $"None is assigned to the project (projects.{turn.Project}.mcp_servers).");
        var launch = await launcher.LaunchAsync(turn, question, cancellationToken);
        return launch switch
        {
            { Running: { } other } => Running(other),
            { RunId: { } id } => $"started as run {id}; its finding comes back to this conversation when it ends",
            _ => $"Not started: {launch.Refusal}",
        };
    }

    private static string Running(string runId) =>
        $"An investigation of this conversation is already running as run {runId}; its finding comes back here when it ends.";
}
