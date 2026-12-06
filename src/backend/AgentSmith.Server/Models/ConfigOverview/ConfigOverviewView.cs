using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>
/// 2026-12-06-6e96a: what the config overview needs beyond the catalog the dashboard already loads — the stored references
/// and the runtime facts. A section the caller may not read is null.
/// </summary>
public sealed record ConfigOverviewView(
    IReadOnlyList<ConfigReference> References,
    IReadOnlyList<ConnectionDiscoveryOverview> Discovery,
    IReadOnlyList<ProjectActivityView>? Activity,
    IReadOnlyList<AgentRunsInUseView>? RunsInUse,
    IReadOnlyList<WebhookOverviewView>? Webhooks,
    IReadOnlyList<PocOverviewView>? Pocs,
    IReadOnlyList<SecretOverviewView>? Secrets);
