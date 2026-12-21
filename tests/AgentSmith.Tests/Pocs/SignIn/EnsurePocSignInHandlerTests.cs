using AgentSmith.Tests.TestSupport;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Removal;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>2026-12-20-7534a: EnsurePocSignIn over the real vault — the PoC's POC_GUARD_KEY is minted once into its own scope
/// and kept; a PoC that signs people in fails on an installation without auth.authority or dialogue.dashboard_url, naming
/// the key; a public one does not; removing the PoC deletes its guard key.</summary>
public sealed class EnsurePocSignInHandlerTests : IDisposable
{
    private const string Authority = "https://login.example.test/tenant/v2.0";
    private const string Dashboard = "https://codeably.example.test";
    private readonly SecretStoreRig _rig = new();
    private string? _origins; // 2026-12-21-4b12: CODEABLY_DASHBOARD_ORIGIN as the run's process holds it

    [Fact]
    public async Task EnsurePocSignIn_Key_MintedOnce()
    {
        var poc = await _rig.PocAsync("guarded-app", "poc-ann");

        var first = await RunAsync(poc, Authority, Dashboard);
        var key = await GuardKeyAsync(poc.Id);
        var second = await RunAsync(poc, Authority, Dashboard);

        first.IsSuccess.Should().BeTrue(first.Message);
        first.Message.Should().Contain("minted");
        second.Message.Should().Contain("kept");
        (await GuardKeyAsync(poc.Id)).Should().Be(key).And.NotBeNullOrEmpty();
        (await _rig.Vault().StatesAsync(SecretScope.Poc(poc.Id), default)).Should().BeEmpty("the key lives in its own scope, not among the PoC's variables");
    }

    [Fact]
    public async Task EnsurePocSignIn_NoDashboardUrl_FailsNamingKey()
    {
        var poc = await _rig.PocAsync("no-dash-app", "poc-ann");

        var result = await RunAsync(poc, Authority, dashboard: null);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(EnsurePocSignInHandler.DashboardUrlKey);
    }

    // 2026-12-21-4b12: the one origin CODEABLY_DASHBOARD_ORIGIN names stands in for an empty dialogue.dashboard_url.
    [Fact]
    public async Task EnsurePocSignInHandler_NoSettingOneOrigin_Passes()
    {
        var poc = await _rig.PocAsync("env-dash-app", "poc-ann");
        _origins = "http://localhost:3000, https://codeably.example.test";

        var result = await RunAsync(poc, Authority, dashboard: null);

        result.IsSuccess.Should().BeTrue(result.Message);
    }

    [Fact]
    public async Task EnsurePocSignInHandler_NeitherSet_NamesBothKeys()
    {
        var poc = await _rig.PocAsync("no-dash-env-app", "poc-ann");

        var result = await RunAsync(poc, Authority, dashboard: null);

        result.Message.Should().Contain("dialogue.dashboard_url (or CODEABLY_DASHBOARD_ORIGIN)");
    }

    [Fact]
    public async Task EnsurePocSignIn_NoAuthority_FailsNamingKey()
    {
        var poc = await _rig.PocAsync("no-auth-app", "poc-ann");

        var result = await RunAsync(poc, authority: null, Dashboard);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(EnsurePocSignInHandler.AuthorityKey);
    }

    [Fact]
    public async Task EnsurePocSignIn_APublicPoc_NeedsNeither()
    {
        var poc = await _rig.PocAsync("open-app", "poc-ann");
        await using (var db = _rig.Db())
            await db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.SignInMode, PocSignInModes.Public));

        var result = await RunAsync(poc, authority: null, dashboard: null);

        result.IsSuccess.Should().BeTrue(result.Message);
    }

    // 2026-12-21-0b32: in PocRender a stop renders no replica, so it serves nobody and is not refused for the installation;
    // its key is still ensured, so the seal holds it.
    [Fact]
    public async Task PocRender_StopWithoutDashboardUrl_Passes()
    {
        var poc = await _rig.PocAsync("stop-app", "poc-ann");

        var result = await RunAsync(poc, authority: null, dashboard: null, new PocDesiredState(0, 1, "sha256:" + new string('0', 64), null));

        result.IsSuccess.Should().BeTrue(result.Message);
        (await GuardKeyAsync(poc.Id)).Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task PocRender_StartWithoutDashboardUrl_FailsNamingKey()
    {
        var poc = await _rig.PocAsync("start-app", "poc-ann");

        var result = await RunAsync(poc, Authority, dashboard: null, new PocDesiredState(1, 1, "sha256:" + new string('0', 64), null));

        result.Message.Should().Contain(EnsurePocSignInHandler.DashboardUrlKey);
    }

    [Fact]
    public async Task PocSecretRemoval_DeletesTheGuardKey()
    {
        var poc = await _rig.PocAsync("gone-app", "poc-ann");
        (await RunAsync(poc, Authority, Dashboard)).IsSuccess.Should().BeTrue();
        var vault = _rig.Vault();

        var (deleted, refusal) = await new PocSecretRemoval(vault, new SecretWrite(vault, Mock.Of<IConfigStore>())).DeleteAsync(poc.Id, "remove-1", default);

        (deleted, refusal).Should().Be((1, (string?)null));
        (await _rig.Vault().StatesAsync(SecretScope.PocGuard(poc.Id), default)).Should().BeEmpty();
    }

    [Fact]
    public void SecretScope_PocGuard_ParsesBack() =>
        SecretScope.Parse(SecretScope.PocGuard(42).Text).Should().Be(SecretScope.PocGuard(42));

    private async Task<string?> GuardKeyAsync(long pocId) =>
        (await _rig.PocValues().ReadGuardAsync(pocId, default)).Values.TryGetValue(PocGuardNames.GuardKey, out var key) ? key.Reveal() : null;

    private Task<CommandResult> RunAsync(Poc poc, string? authority, string? dashboard, PocDesiredState? act = null)
    {
        var pipeline = new PipelineContext();
        if (act is not null) pipeline.Set(ContextKeys.PocDesiredState, act);
        pipeline.Set(ContextKeys.PocId, poc.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        pipeline.Set(ContextKeys.RunId, "deploy-1");
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        config.Dialogue.DashboardUrl = dashboard;
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var bootstrap = BootstrapConfig.Default() with { Auth = new TokenAuthorityConfig { Authority = authority } };
        var vault = _rig.Vault();
        var scopes = new ServiceCollection().AddScoped(_ => new SecretWrite(vault, Mock.Of<IConfigStore>())).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();
        var keys = new PocGuardKeyStore(_rig.PocValues(), scopes, new PocGuardKeys());
        return new EnsurePocSignInHandler(_rig.Variables(), keys, source, DashboardAddressRig.With(_origins), bootstrap)
            .ExecuteAsync(new EnsurePocSignInContext(pipeline, new ResolvedProject { Name = poc.Project }, PocSeeds.From(pipeline)), default);
    }

    public void Dispose() => _rig.Dispose();
}
