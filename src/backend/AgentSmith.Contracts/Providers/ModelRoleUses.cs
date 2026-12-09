namespace AgentSmith.Contracts.Providers;

/// <summary>2026-12-09-d143b: one use of a model role — what asks for a model, and on which role.</summary>
public sealed record ModelRoleUse(string Id, TaskType Role, string Label);

/// <summary>
/// 2026-12-09-d143b: every use of a model role, stated once. A call site names its use and takes the role from it, so
/// the Activities tab lists under each role what the code actually runs on it, and cannot drift from it.
/// </summary>
public static class ModelRoleUses
{
    public static ModelRoleUse CodingMaster { get; } = new("coding-master", TaskType.Primary, "Coding, analysis and discussion masters");
    public static ModelRoleUse ScanMaster { get; } = new("scan-master", TaskType.Primary, "Scan and review masters");
    public static ModelRoleUse PocBuildTurn { get; } = new("poc-build-turn", TaskType.Primary, "PoC conversation");
    public static ModelRoleUse SubAgents { get; } = new("sub-agents", TaskType.Primary, "Sub-agents");
    public static ModelRoleUse GateRetry { get; } = new("gate-retry", TaskType.Primary, "Gate retries");
    public static ModelRoleUse SeriesMaster { get; } = new("series-master", TaskType.Primary, "Series master");
    public static ModelRoleUse SeriesNotes { get; } = new("series-notes", TaskType.Primary, "Series master notes");
    public static ModelRoleUse SeriesVerify { get; } = new("series-verify", TaskType.Primary, "Series verification");
    public static ModelRoleUse BaseMerge { get; } = new("base-merge", TaskType.Primary, "Base branch merge");
    public static ModelRoleUse AdminAssistant { get; } = new("admin-assistant", TaskType.Primary, "Admin assistant (on the admin agent)");
    public static ModelRoleUse FrontDesk { get; } = new("front-desk", TaskType.Primary, "Chat front desk (on the admin agent)");
    public static ModelRoleUse DesignTurn { get; } = new("design-turn", TaskType.SpecWriting, "Design partner's turn (Work it out)");
    public static ModelRoleUse SpecReview { get; } = new("spec-review", TaskType.Reasoning, "Spec review");
    public static ModelRoleUse FindingRefutation { get; } = new("finding-refutation", TaskType.Reasoning, "Finding refutation");
    public static ModelRoleUse RepoScope { get; } = new("repo-scope", TaskType.Planning, "Repository scope");
    public static ModelRoleUse ThemeDraft { get; } = new("theme-draft", TaskType.Planning, "Theme from screenshots");
    public static ModelRoleUse ClientSurface { get; } = new("client-surface", TaskType.Scout, "Client call sites");
    public static ModelRoleUse RegistryAuth { get; } = new("registry-auth", TaskType.Scout, "Registry auth staging");
    public static ModelRoleUse BootstrapDocument { get; } = new("bootstrap-document", TaskType.Scout, "Bootstrap document type");
    public static ModelRoleUse KnowledgeCompile { get; } = new("knowledge-compile", TaskType.Summarization, "Knowledge compile");
    public static ModelRoleUse MasterReport { get; } = new("master-report", TaskType.Summarization, "Master report reading");
    public static ModelRoleUse PocScanExplanation { get; } = new("poc-scan-explanation", TaskType.Summarization, "PoC scan explanation");
    public static ModelRoleUse DialogDigest { get; } = new("dialog-digest", TaskType.Summarization, "Conversation digest");
    public static ModelRoleUse Compaction { get; } = new("compaction", TaskType.Summarization, "Context compaction");
    public static ModelRoleUse ConnectionProbe { get; } = new("connection-probe", TaskType.Summarization, "Connection test");
    public static ModelRoleUse ComponentDiscovery { get; } = new("component-discovery", TaskType.ContextGeneration, "Component discovery");
    public static ModelRoleUse ContextFiles { get; } = new("context-files", TaskType.ContextGeneration, "Context files");
    public static ModelRoleUse CodeMap { get; } = new("code-map", TaskType.CodeMapGeneration, "Code map");

    public static IReadOnlyList<ModelRoleUse> All { get; } =
    [
        CodingMaster, ScanMaster, PocBuildTurn, SubAgents, GateRetry, SeriesMaster, SeriesNotes, SeriesVerify, BaseMerge,
        AdminAssistant, FrontDesk, DesignTurn, SpecReview, FindingRefutation, RepoScope, ThemeDraft, ClientSurface,
        RegistryAuth, BootstrapDocument, KnowledgeCompile, MasterReport, PocScanExplanation, DialogDigest, Compaction,
        ConnectionProbe, ComponentDiscovery, ContextFiles, CodeMap,
    ];

    /// <summary>The use a master loop runs as: the design partner's turn writes specs on its own role; a PoC
    /// conversation codes; an observation-schema master scans or reviews; every other master codes, analyses or
    /// discusses (2026-12-09-d143a: only the design turn leaves primary).</summary>
    public static ModelRoleUse MasterOf(string? pipelineName, bool observationMaster) =>
        string.Equals(pipelineName, Commands.PipelinePresets.SpecDialogName, StringComparison.OrdinalIgnoreCase) ? DesignTurn
        : string.Equals(pipelineName, Commands.PipelinePresets.PocBuildName, StringComparison.OrdinalIgnoreCase) ? PocBuildTurn
        : observationMaster ? ScanMaster
        : CodingMaster;

    /// <summary>The uses of <paramref name="role"/>, in table order.</summary>
    public static IReadOnlyList<ModelRoleUse> Of(TaskType role) => [.. All.Where(u => u.Role == role)];
}
