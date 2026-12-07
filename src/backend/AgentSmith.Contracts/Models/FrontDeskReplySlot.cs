namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-06-d153d: the holder a front-desk turn's runner seeds and reads back after the run — the pipeline context
/// never leaves the run, so the CollectFrontDeskReply step writes the reply here.
/// </summary>
public sealed class FrontDeskReplySlot
{
    public string? Reply { get; set; }
}
