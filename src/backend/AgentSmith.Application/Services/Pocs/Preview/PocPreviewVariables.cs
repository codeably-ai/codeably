namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-14-666cd: what PocPreviewSeal hands the commit of the PoC's own variables (ContextKeys.PocPreviewVariables)
/// — the PoC secrets it sealed beside the preview's, which the app container reads by name (appSecrets), and the variables
/// stamp the commit records in Poc.PreviewRendered. Names and a digest only, so it is checkpointed.</summary>
public sealed record PocPreviewVariables(IReadOnlyList<string> AppSecrets, string Stamp);
