using System.Security.Claims;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Diagnostics;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: composes the overview by grant. References and discovery come with the route's config.read; activity
/// with runs.read in the caller's project scope; runs in use with runs.read held everywhere; webhooks with diagnostics.read;
/// PoCs with pocs.read; secrets with secrets.read held everywhere. A section without its grant is null, and an installation
/// that enforces nothing grants every section.
/// </summary>
internal sealed class ConfigOverviewReader(
    ProjectAccess access, CallerProjectScope scopes, IConfigReferenceReader references,
    IConnectionDiscoveryOverviewReader discovery, IProjectActivityReader activity, IAgentRunsInUseReader runsInUse,
    IWebhookStatusReader webhooks, IPocOverviewReader pocs, ISecretOverviewReader secrets) : IConfigOverviewReader
{
    public async Task<ConfigOverviewView> ReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) => new(
        await references.ReadAllAsync(cancellationToken),
        await discovery.ReadAsync(cancellationToken),
        await ActivityAsync(user, cancellationToken),
        Everywhere(user, Permissions.RunsRead) ? await runsInUse.ReadAsync(cancellationToken) : null,
        Everywhere(user, Permissions.DiagnosticsRead) ? await WebhooksAsync(cancellationToken) : null,
        Everywhere(user, Permissions.PocsRead) ? await pocs.ReadAsync(user, cancellationToken) : null,
        Everywhere(user, Permissions.SecretsRead) ? await secrets.ReadAsync(cancellationToken) : null);

    private async Task<IReadOnlyList<ProjectActivityView>?> ActivityAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        !access.Enforcing || access.HoldsAnywhere(user, Permissions.RunsRead)
            ? await activity.ReadAsync(scopes.For(user, Permissions.RunsRead), cancellationToken)
            : null;

    private async Task<IReadOnlyList<WebhookOverviewView>> WebhooksAsync(CancellationToken cancellationToken) =>
        [.. (await webhooks.ReadAsync(cancellationToken)).Select(WebhookOverviewView.Map)];

    private bool Everywhere(ClaimsPrincipal user, string permission) =>
        !access.Enforcing || access.HoldsEverywhere(user, [permission]);
}
