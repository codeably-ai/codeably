namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: one talk call as read — a message, or a decision, or neither (a call for the reply of a turn
/// still running); the project a first call opens on; the conversation a later call continues.
/// </summary>
/// <param name="Since">2026-12-11-470dc: the cursor an earlier still-running answer gave — the newest step seq it had read.</param>
internal sealed record TalkRequest(
    string? Message, string? Project, string? Conversation, TalkDecision? Decide, int? Since = null)
{
    /// <summary>What this call says in the conversation; null when it only collects a reply.</summary>
    public string? Says => Decide?.Word ?? Message;
}
