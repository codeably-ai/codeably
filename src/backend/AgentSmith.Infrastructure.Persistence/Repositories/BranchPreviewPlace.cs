namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-20-7534j: where a ticket branch's preview lives — what its Previews row is created with on the first
/// wake: the project and ticket, the branch codeably/&lt;ticket&gt;, the project repository and folder it is read from, the
/// PoC target it runs on and its key.</summary>
public sealed record BranchPreviewPlace(
    string Project, string Ticket, string Branch, string Repo, string Folder, string Target, string Key);
