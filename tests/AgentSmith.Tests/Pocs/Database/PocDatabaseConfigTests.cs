using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: pocs.targets[].database — a provider codeably provisions and a named admin secret; a dangling
/// secret is a load finding.</summary>
public sealed class PocDatabaseConfigTests
{
    [Fact]
    public void Problems_ASoundBlock_HasNone() =>
        new PocDatabaseConfig { Provider = PocDatabaseProviders.SqlServer, AdminSecret = "poc_db_admin" }.Problems("main").Should().BeEmpty();

    [Fact]
    public void Problems_AnUnknownProviderAndNoSecret_NameTheKeysAndTheReason()
    {
        var problems = new PocDatabaseConfig { Provider = "mysql" }.Problems("main").ToList();

        problems.Should().HaveCount(2);
        problems[0].Should().Contain("pocs.targets[].database.provider of target 'main' is 'mysql'").And.Contain("sqlserver or postgres");
        problems[1].Should().Contain("admin_secret of target 'main' is empty");
    }

    [Fact]
    public void Problems_TheTarget_CarriesItsDatabaseProblems()
    {
        var target = PocsConfigTests.Sound().Targets[0];
        target.Database = new PocDatabaseConfig { Provider = PocDatabaseProviders.Postgres };

        target.Problems().Should().ContainSingle(p => p.Contains("admin_secret"));
    }

    [Fact]
    public void Findings_AnAdminSecretTheCatalogLacks_IsFound()
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        config.Pocs.Targets[0].Database = new PocDatabaseConfig { Provider = PocDatabaseProviders.Postgres, AdminSecret = "missing" };

        PocTargetReferences.Findings(config).Should().Contain(f => f.Reason.Contains("admin_secret of target 'main' names 'missing'"));
    }

    [Fact]
    public void AppName_EachProvider_IsTheTemplatesTypeOrmType()
    {
        PocDatabaseProviders.AppName(PocDatabaseProviders.SqlServer).Should().Be("mssql");
        PocDatabaseProviders.AppName(PocDatabaseProviders.Postgres).Should().Be("postgres");
    }
}
