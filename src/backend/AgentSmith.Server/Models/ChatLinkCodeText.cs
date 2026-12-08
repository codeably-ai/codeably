namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153a: a fresh link code and the hash it is stored under. <see cref="ToString"/> leaves the code out, so
/// a record that reaches a log line names nothing usable.
/// </summary>
public sealed record ChatLinkCodeText(string Code, string Hash)
{
    public override string ToString() => $"{nameof(ChatLinkCodeText)} {{ Hash = {Hash} }}";
}
