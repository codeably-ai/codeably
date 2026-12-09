namespace AgentSmith.Server.Services.Pocs.Templates;

/// <summary>2026-12-09-06d8: one uploaded version of the installation's PoC template — its id, the uploaded file's name,
/// its size in bytes and when it was uploaded.</summary>
public sealed record PocTemplateVersionView(string Id, string FileName, long Bytes, DateTimeOffset At);
