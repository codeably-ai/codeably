namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>
/// 2026-12-06-6e96a: one project's tickets at a glance — a person's holds, running attempts, open pull requests, and the
/// tickets still open (every bucket but done, closed, failed and pr-closed).
/// </summary>
public sealed record ProjectActivityView(string Project, int NeedsYou, int Running, int OpenPullRequests, int OpenTickets);
