using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Providers.DraftChecks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: the database section's Test — values, then the admin secret, then whether the server reaches
/// the database, reporting its version.</summary>
public sealed class PocDatabaseDraftCheckTests
{
    private readonly Mock<IPocDatabaseProvisioner> _provisioner = new();
    private readonly Mock<ISecretValues> _secrets = new();

    public PocDatabaseDraftCheckTests() => _provisioner.SetupGet(p => p.Provider).Returns(PocDatabaseProviders.SqlServer);

    [Fact]
    public async Task Run_ReachableDatabase_PassesWithTheVersion()
    {
        _secrets.Setup(s => s.Resolve("poc_db_admin")).Returns("Server=sql;Database=pocs");
        _provisioner.Setup(p => p.VersionAsync("Server=sql;Database=pocs", It.IsAny<CancellationToken>())).ReturnsAsync("Microsoft SQL Server 2022");

        var report = await RunAsync(PocDatabaseProviders.SqlServer);

        report.Steps.Select(s => (s.Key, s.Ok)).Should().Equal((DraftCheckStep.Secret, true), (DraftCheckStep.Host, true));
        report.Steps[1].Detail.Should().Contain("Microsoft SQL Server 2022");
    }

    [Fact]
    public async Task Run_UnreachableDatabase_FailsTheHostStep()
    {
        _secrets.Setup(s => s.Resolve("poc_db_admin")).Returns("Server=sql");
        _provisioner.Setup(p => p.VersionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("timeout"));

        var report = await RunAsync(PocDatabaseProviders.SqlServer);

        report.Steps[^1].Should().Match<DraftCheckStep>(s => s.Key == DraftCheckStep.Host && !s.Ok && s.Detail.Contains("timeout"));
    }

    [Fact]
    public async Task Run_ASecretWithoutValue_FailsTheSecretStep_AndConnectsNowhere()
    {
        var report = await RunAsync(PocDatabaseProviders.SqlServer);

        report.Steps.Should().ContainSingle().Which.Should().Match<DraftCheckStep>(s => s.Key == DraftCheckStep.Secret && !s.Ok);
        _provisioner.Verify(p => p.VersionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Run_AnUnknownProvider_FailsTheValuesStep() =>
        (await RunAsync("oracle")).Steps.Should().ContainSingle().Which.Key.Should().Be(DraftCheckStep.Values);

    private Task<DraftCheckReport> RunAsync(string provider) =>
        new PocDatabaseDraftCheck([_provisioner.Object], _secrets.Object, NullLogger<PocDatabaseDraftCheck>.Instance)
            .RunAsync(new PocDatabaseCheckRequest("main", new PocDatabaseConfig { Provider = provider, AdminSecret = "poc_db_admin" }), default);
}
