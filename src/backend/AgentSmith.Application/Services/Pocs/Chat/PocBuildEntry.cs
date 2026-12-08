namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: one file of the PoC folder in the build sandbox — its path relative to the folder, its size
/// and its sha256.</summary>
public sealed record PocBuildEntry(string Path, long Size, string Sha);
