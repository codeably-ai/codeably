namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-10-0bcec: one upload of a PoC conversation as its build sandbox holds it — the folder under /work/uploads, whether
/// it is an image, and its files' paths inside that folder; <paramref name="Failure"/> says why it could not be copied.
/// </summary>
public sealed record PocBuildUpload(string Folder, bool IsImage, IReadOnlyList<string> Files, string? Failure = null);
