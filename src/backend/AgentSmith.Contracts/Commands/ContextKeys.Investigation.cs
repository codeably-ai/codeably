namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-20-7534h: what an investigate run is seeded with by the conversation that asked for it, and what a design
/// turn carries to start one.</summary>
public static partial class ContextKeys
{
    /// <summary>The question the conversation asked, the user prompt of the investigation master.</summary>
    public const string InvestigationQuestion = "InvestigationQuestion";

    /// <summary>The conversation (session id) the finding goes back to.</summary>
    public const string InvestigationConversation = "InvestigationConversation";

    /// <summary>The poster who asked, by id and by name, and whether they held runs.control when they asked.</summary>
    public const string InvestigationPoster = "InvestigationPoster";

    /// <inheritdoc cref="InvestigationPoster"/>
    public const string InvestigationPosterName = "InvestigationPosterName";

    /// <inheritdoc cref="InvestigationPoster"/>
    public const string InvestigationMayStartRuns = "InvestigationMayStartRuns";

    /// <summary>The finding CollectInvestigationFinding read (InvestigationFinding).</summary>
    public const string InvestigationFinding = "InvestigationFinding";

    /// <summary>A design turn's InvestigationTurn: its project, conversation and poster, from which investigate starts.</summary>
    public const string SpecDialogInvestigationTurn = "SpecDialogInvestigationTurn";
}
