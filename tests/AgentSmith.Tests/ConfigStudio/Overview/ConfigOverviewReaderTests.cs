using System.Security.Claims;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Config.Overview;
using AgentSmith.Server.Services.Diagnostics;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using Moq;
using static AgentSmith.Tests.Server.Auth.ProjectBindingTests;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: each overview section comes with its grant and is null without it — runs.read in a project gives
/// that project's activity but no runs in use, which need runs.read everywhere; an unenforcing installation grants all.
/// </summary>
public sealed class ConfigOverviewReaderTests
{
    private static readonly TokenAuthorityConfig Enforcing = new() { Enforce = true, NameClaim = "preferred_username" };
    private readonly Mock<IProjectActivityReader> _activity = new();
    private ProjectScope? _scope;

    public ConfigOverviewReaderTests() =>
        _activity.Setup(a => a.ReadAsync(It.IsAny<ProjectScope>(), It.IsAny<CancellationToken>()))
            .Callback<ProjectScope, CancellationToken>((scope, _) => _scope = scope)
            .ReturnsAsync([new ProjectActivityView("alpha", 1, 0, 0, 2)]);

    [Fact]
    public async Task ConfigOverviewReader_NoRuntimeGrant_AnswersOnlyReferencesAndDiscovery()
    {
        var view = await Reader(Enforcing, Mapping()).ReadAsync(Caller(("groups", "nobody")), CancellationToken.None);

        view.References.Should().ContainSingle();
        view.Discovery.Should().ContainSingle();
        view.Activity.Should().BeNull();
        view.RunsInUse.Should().BeNull();
        view.Webhooks.Should().BeNull();
        view.Pocs.Should().BeNull();
        view.Secrets.Should().BeNull();
    }

    [Fact]
    public async Task ConfigOverviewReader_ProjectBoundRunsRead_GivesThatProjectsActivityButNoRunsInUse()
    {
        var mapping = Mapping(Binding("alpha", groups: ["alpha-team"], roles: [BuiltInRoles.Reader]));

        var view = await Reader(Enforcing, mapping).ReadAsync(Caller(("groups", "alpha-team")), CancellationToken.None);

        view.Activity.Should().ContainSingle().Which.Project.Should().Be("alpha");
        _scope!.Only.Should().Equal("alpha");
        view.RunsInUse.Should().BeNull("runs in use count every deployment, so they need runs.read everywhere");
        view.Webhooks.Should().BeNull("diagnostics.read held in one project is not held everywhere");
    }

    [Fact]
    public async Task ConfigOverviewReader_GlobalReader_GetsActivityRunsInUseAndWebhooksButNoPocsOrSecrets()
    {
        var view = await Reader(Enforcing, Global(BuiltInRoles.Reader)).ReadAsync(Caller(("groups", "everyone")), CancellationToken.None);

        view.Activity.Should().NotBeNull();
        _scope!.Only.Should().BeNull("a global hold reads every project");
        view.RunsInUse.Should().ContainSingle();
        view.Webhooks.Should().ContainSingle().Which.Should().Be(new WebhookOverviewView("github", true, null));
        view.Pocs.Should().BeNull();
        view.Secrets.Should().BeNull();
    }

    [Fact]
    public async Task ConfigOverviewReader_PocRole_GetsPocsAlone()
    {
        var view = await Reader(Enforcing, Global(BuiltInRoles.Poc)).ReadAsync(Caller(("groups", "everyone")), CancellationToken.None);

        view.Pocs.Should().ContainSingle();
        view.Activity.Should().BeNull();
        view.RunsInUse.Should().BeNull();
        view.Webhooks.Should().BeNull();
        view.Secrets.Should().BeNull();
    }

    [Fact]
    public async Task ConfigOverviewReader_Admin_GetsEverySection()
    {
        var view = await Reader(Enforcing, Global(BuiltInRoles.Admin)).ReadAsync(Caller(("groups", "everyone")), CancellationToken.None);

        new object?[] { view.Activity, view.RunsInUse, view.Webhooks, view.Pocs, view.Secrets }.Should().NotContainNulls();
    }

    [Fact]
    public async Task ConfigOverviewReader_NothingEnforced_GetsEverySection()
    {
        var off = new TokenAuthorityConfig { NameClaim = "preferred_username" };

        var view = await Reader(off, Mapping()).ReadAsync(new ClaimsPrincipal(), CancellationToken.None);

        new object?[] { view.Activity, view.RunsInUse, view.Webhooks, view.Pocs, view.Secrets }.Should().NotContainNulls();
    }

    private ConfigOverviewReader Reader(TokenAuthorityConfig auth, RoleMappingConfig mapping)
    {
        var access = ProjectScopeUnderTest.Access(auth, ResolverUnderTest.Over(auth, new StoredMappingStub(mapping)), "alpha", "beta");
        var references = new Mock<IConfigReferenceReader>();
        references.Setup(r => r.ReadAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new ConfigReference("project", "alpha", "agent", "claude")]);
        var discovery = new Mock<IConnectionDiscoveryOverviewReader>();
        discovery.Setup(r => r.ReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new ConnectionDiscoveryOverview("gh", 3, null, null, null)]);
        var runs = new Mock<IAgentRunsInUseReader>();
        runs.Setup(r => r.ReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new AgentRunsInUseView("claude", 1, 2)]);
        var webhooks = new Mock<IWebhookStatusReader>();
        webhooks.Setup(r => r.ReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new WebhookStatus("github", true, null)]);
        var pocs = new Mock<IPocOverviewReader>();
        pocs.Setup(r => r.ReadAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new PocOverviewView(1, "todo", "main", "alpha", "ready", null, 3, false, null, null)]);
        var secrets = new Mock<ISecretOverviewReader>();
        secrets.Setup(r => r.ReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new SecretOverviewView("token", true, null)]);
        return new ConfigOverviewReader(access, new CallerProjectScope(access), references.Object, discovery.Object, _activity.Object,
            runs.Object, webhooks.Object, pocs.Object, secrets.Object);
    }

    private static RoleMappingConfig Global(string role)
    {
        var mapping = Mapping();
        mapping.GroupRoles["everyone"] = [role];
        return mapping;
    }

    private static ClaimsPrincipal Caller(params (string Type, string Value)[] claims) => ResolverUnderTest.Caller(Enforcing, claims);
}
