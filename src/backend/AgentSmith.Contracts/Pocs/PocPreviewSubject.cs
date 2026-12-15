namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3e: the Poc row as a preview run reads it — its key, address, target and branch place, whether it
/// keeps data in a database, and its preview's state, last activity (UTC ticks), template version and the dashboard origin
/// its workspace last asked from. 2026-12-14-666cd: and the PoC's plain variables (Poc.PlainVariablesJson), which the
/// preview's environment carries as the deployment's does.</summary>
public sealed record PocPreviewSubject(
    long PocId, string Name, string Address, string Target, string Branch, string Folder, string? DatabaseKind,
    string? PreviewState, long? PreviewActiveAtTicks, string? PreviewTemplateVersion, string? PreviewOrigin = null,
    string? PlainVariablesJson = null);
