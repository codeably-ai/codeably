namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: opens one PoC's stored secret variables for the step that seals them — never for anything
/// that shows or returns them.</summary>
public interface IPocVariableValues
{
    Task<PocVariableValues> ReadAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-07-77d3e: the stored values of the PoC's preview app (SecretScope.PocPreview), for its seal and its
    /// sync and view token — never shown.</summary>
    Task<PocVariableValues> ReadPreviewAsync(long pocId, CancellationToken ct);
}
