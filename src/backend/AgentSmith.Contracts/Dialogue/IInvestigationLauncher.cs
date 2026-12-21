namespace AgentSmith.Contracts.Dialogue;

/// <summary>2026-12-20-7534h: starts the investigate run of a conversation — one at a time per conversation, recorded on the
/// conversation (SpecDialogSessions.InvestigationRunId) before the run is dispatched.</summary>
public interface IInvestigationLauncher
{
    /// <summary>The investigation of this conversation still out, or null.</summary>
    Task<string?> RunningAsync(string conversation, CancellationToken ct);

    /// <summary>The agent an investigate run of this project runs with, resolved as the run resolves it (the project's
    /// pipeline entry, else the project's agent): its catalog id and provider.</summary>
    (string? AgentId, string? AgentProvider) AgentOf(string project);

    /// <summary>Claims the conversation's investigation slot and dispatches the run.</summary>
    Task<InvestigationLaunch> LaunchAsync(InvestigationTurn turn, string question, CancellationToken ct);
}

/// <summary>2026-12-20-7534h: a started run, the run already out, or why nothing started.</summary>
public sealed record InvestigationLaunch(string? RunId, string? Running = null, string? Refusal = null);
