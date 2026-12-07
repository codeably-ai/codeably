namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: the caller's explicit decision on an offered draft — its proposal id, approved or rejected.</summary>
internal sealed record TalkDecision(string ProposalId, bool Approve)
{
    /// <summary>The word the spec-dialog route reads as this decision, as the dashboard's card sends it.</summary>
    public string Word => Approve ? "approve" : "reject";
}
