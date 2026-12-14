namespace AgentSmith.Server.Services.Sketches;

/// <summary>
/// 2026-12-14-666cb: one key's sketch on the Sketches page — its newest version, which door serves it
/// (<see cref="Origin"/>: work-it-out or poc), the conversation it came from and how to open it, who owns that conversation,
/// and its tags: used as template (a ratified version), link shared (an unrevoked link to any version), built as PoC
/// (accepted in a PoC conversation that has its PoC).
/// </summary>
public sealed record SketchTile(
    string Origin, string SessionId, string Key, int Version, bool HasShot, DateTimeOffset At, string Subject, string Author,
    string? OpenDialogId, long? PocId, bool Ratified, bool Shared, bool BuiltAsPoc)
{
    public const string WorkItOut = "work-it-out";

    public const string Poc = "poc";
}
