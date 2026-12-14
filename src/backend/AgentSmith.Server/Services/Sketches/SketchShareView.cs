namespace AgentSmith.Server.Services.Sketches;

/// <summary>2026-12-14-666cb: one share link as its panel lists it — its id (to revoke it), the path that serves it on this
/// host, the version it shows, and when and by whom it was made.</summary>
public sealed record SketchShareView(long Id, string Path, string Key, int Version, DateTimeOffset CreatedAt, string CreatedBy);
