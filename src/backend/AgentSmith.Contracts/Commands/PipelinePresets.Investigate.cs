namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>2026-12-20-7534h: an investigation a Work it out conversation asked for — the master reads the project's
    /// connections and the code on the default branch and answers one finding, which goes back to the conversation.</summary>
    public const string InvestigateName = "investigate";

    /// <summary>2026-12-20-7534h: the master an investigate run loads (agent-smith-skills), output_schema finding.</summary>
    public const string InvestigationMaster = "investigation-master";

    public static readonly IReadOnlyList<string> Investigate =
    [
        CommandNames.LoadCatalog,
        CommandNames.CheckoutSource,
        CommandNames.LoadContext,
        CommandNames.AgenticMaster,
        CommandNames.CollectInvestigationFinding,
    ];
}
