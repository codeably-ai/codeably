using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: EnsurePocDatabase over the real variable store and vault — a PoC without a database is a
/// no-op; one with a database gets its schema ensured and DB_URL, DB_SCHEMA (secret) and DB_PROVIDER (plain); a second run
/// reuses the password.</summary>
public sealed class EnsurePocDatabaseHandlerTests : IDisposable
{
    private const string Admin = "Host=db.example.internal;Port=5432;Database=pocs;Username=admin;Password=admin-pass";
    private readonly SecretStoreRig _rig = new();
    private readonly Mock<IPocDatabaseProvisioner> _provisioner = new();
    private readonly List<string> _passwords = [];

    public EnsurePocDatabaseHandlerTests()
    {
        _provisioner.SetupGet(p => p.Provider).Returns(PocDatabaseProviders.Postgres);
        _provisioner.Setup(p => p.EnsureAsync(Admin, It.IsAny<PocDatabaseNames>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, PocDatabaseNames, string, CancellationToken>((_, _, password, _) => _passwords.Add(password)).Returns(Task.CompletedTask);
        _provisioner.Setup(p => p.Url(Admin, It.IsAny<PocDatabaseNames>(), It.IsAny<string>()))
            .Returns<string, PocDatabaseNames, string>((_, names, password) => $"postgres://{names.Login}:{password}@db.example.internal:5432/pocs");
    }

    [Fact]
    public async Task Execute_APocWithoutADatabase_IsANoOp()
    {
        var poc = await _rig.PocAsync("plain-app", "poc-ann");

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("nothing to ensure");
        _provisioner.Verify(p => p.EnsureAsync(It.IsAny<string>(), It.IsAny<PocDatabaseNames>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        (await _rig.Vault().StatesAsync(SecretScope.Poc(poc.Id), default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_APocWithADatabase_EnsuresItsSchema_AndSetsTheThreeVariables()
    {
        var poc = await DatabasePocAsync("data-app");

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeTrue(result.Message);
        _provisioner.Verify(p => p.EnsureAsync(Admin, PocDatabaseNames.For(poc.Id), It.IsAny<string>(), It.IsAny<CancellationToken>()));
        var values = (await _rig.PocValues().ReadAsync(poc.Id, default)).Values;
        values[PocDatabaseVariables.Url].Reveal().Should().Be($"postgres://{PocDatabaseNames.For(poc.Id).Login}:{_passwords[0]}@db.example.internal:5432/pocs");
        values[PocDatabaseVariables.Schema].Reveal().Should().Be(PocDatabaseNames.For(poc.Id).Schema);
        var plain = (await _rig.Variables().ReadAsync(poc.Id, default))!.Plain;
        plain.Should().ContainSingle(v => v.Name == PocDatabaseVariables.Provider).Which.Value.Should().Be("postgres");
    }

    [Fact]
    public async Task Execute_ASecondRun_ReusesThePassword_AndKeepsOneProviderVariable()
    {
        var poc = await DatabasePocAsync("again-app");

        (await RunAsync(poc)).IsSuccess.Should().BeTrue();
        (await RunAsync(poc)).IsSuccess.Should().BeTrue();

        _passwords.Should().HaveCount(2);
        _passwords[1].Should().Be(_passwords[0]);
        (await _rig.Variables().ReadAsync(poc.Id, default))!.Plain.Should().ContainSingle(v => v.Name == PocDatabaseVariables.Provider);
    }

    [Fact]
    public async Task Execute_ADatabaseThatRefuses_FailsNamingTheReason_AndWritesNothing()
    {
        var poc = await DatabasePocAsync("down-app");
        _provisioner.Setup(p => p.EnsureAsync(Admin, It.IsAny<PocDatabaseNames>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("connection refused"));

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(PocDatabaseNames.For(poc.Id).Schema).And.Contain("connection refused");
        (await _rig.Vault().StatesAsync(SecretScope.Poc(poc.Id), default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_ATargetWithoutADatabase_FailsNamingTheKey()
    {
        var poc = await DatabasePocAsync("nodb-app");

        var result = await RunAsync(poc, withDatabase: false);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("pocs.targets[].database of target 'main' is not set");
    }

    private async Task<Poc> DatabasePocAsync(string name)
    {
        var poc = await _rig.PocAsync(name, "poc-ann");
        await using var db = _rig.Db();
        await db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.DatabaseKind, PocDatabaseKinds.Database));
        return poc;
    }

    private Task<CommandResult> RunAsync(Poc poc, bool withDatabase = true)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocId, poc.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        pipeline.Set(ContextKeys.RunId, "deploy-1");
        return Handler(withDatabase).ExecuteAsync(new EnsurePocDatabaseContext(pipeline, new ResolvedProject { Name = poc.Project }, PocSeeds.From(pipeline)), default);
    }

    private EnsurePocDatabaseHandler Handler(bool withDatabase)
    {
        var pocs = PocsConfigTests.Sound();
        if (withDatabase) pocs.Targets[0].Database = new PocDatabaseConfig { Provider = PocDatabaseProviders.Postgres, AdminSecret = "poc_db_admin" };
        var config = new AgentSmithConfig { Pocs = pocs };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var secrets = Mock.Of<ISecretValues>(s => s.Resolve("poc_db_admin") == Admin);
        var provisioning = new PocDatabaseProvisioning(new PocDatabaseAdmin([_provisioner.Object], secrets), new PocDatabasePasswordMint(),
            NullLogger<PocDatabaseProvisioning>.Instance);
        var vault = _rig.Vault();
        var writer = new PocDatabaseVariableWriter(new SecretWrite(vault, Mock.Of<IConfigStore>()), _rig.Variables(), TimeProvider.System);
        return new EnsurePocDatabaseHandler(_rig.Variables(), _rig.PocValues(), source, provisioning, writer,
            NullLogger<EnsurePocDatabaseHandler>.Instance);
    }

    public void Dispose() => _rig.Dispose();
}
