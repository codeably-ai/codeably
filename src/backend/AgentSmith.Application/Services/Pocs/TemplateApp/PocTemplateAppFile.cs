namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: one file of the PoC template app — its path from the app's root, with forward slashes,
/// and its bytes.</summary>
public sealed record PocTemplateAppFile(string Path, byte[] Bytes);
