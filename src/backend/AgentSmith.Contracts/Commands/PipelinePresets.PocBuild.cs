namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>2026-12-07-77d3f: one turn of a PoC conversation — Work it out's turn bound to a PoC. Its master writes the
    /// app in a build sandbox of the conversation's own (PocBuildCheckout puts the PoC's folder there), and every change is
    /// written to the PoC's branch and pushed into its preview afterwards (PocBuildPublishChanges).</summary>
    public const string PocBuildName = "poc-build";

    public static readonly IReadOnlyList<string> PocBuild =
    [
        CommandNames.LoadCatalog,
        CommandNames.PocBuildCheckout,
        CommandNames.AgenticMaster, // loads poc-builder-master
        CommandNames.PocBuildPublishChanges,
        CommandNames.CollectSpecDialogReply,
    ];

    /// <summary>2026-12-07-77d3f: removes an expired drafting PoC that was never published — its preview's file (and so its
    /// namespace), then everything PocRemove removes. Started by the lifetime pass.</summary>
    public const string PocDraftRemoveName = "poc-draft-remove";

    public static readonly IReadOnlyList<string> PocDraftRemove =
    [
        CommandNames.LoadCatalog, CommandNames.PocAct, CommandNames.PocPreviewRender, CommandNames.PocPreviewCommit,
        CommandNames.PocRemove,
    ];

    /// <summary>2026-12-07-77d3f: a conversation turn — the design partner's (spec-dialog) or a PoC's (poc-build): run in
    /// process with a transcript and a reply slot, registered as a design turn.</summary>
    public static bool IsConversationTurn(string? pipelineName) =>
        string.Equals(pipelineName, SpecDialogName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(pipelineName, PocBuildName, StringComparison.OrdinalIgnoreCase);
}
