namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-21-5fc2: a ticket branch preview as its removal reads it — its row, the ticket and branch it shows, the
/// project repository the branch lives in, its key and the PoC target it runs on.</summary>
public sealed record BranchPreview(PreviewId Id, string Ticket, string Branch, string Repo, string Key, string Target);
