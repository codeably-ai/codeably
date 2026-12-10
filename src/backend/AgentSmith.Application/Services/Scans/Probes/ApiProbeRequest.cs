namespace AgentSmith.Application.Services.Scans.Probes;

/// <summary>2026-12-10-0e50c: one request a scan sends of its own — a path under the target, never a URL.</summary>
public sealed record ApiProbeRequest(
    string Method,
    string Path,
    string? Persona = null,
    string? Query = null,
    string? Body = null,
    IReadOnlyDictionary<string, string>? Headers = null);
