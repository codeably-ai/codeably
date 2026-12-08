using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;

namespace AgentSmith.Tests.Server;

/// <summary>2026-12-08-6bf4: a missing config file stops the server and migrate with one line that says where it looked.</summary>
public sealed class ConfigFileRequirementTests
{
    private static Func<string, bool> Existing(params string[] files) => path => files.Contains(path);

    [Fact]
    public void Refusal_FileMissingAtDefault_NamesPathAndConfigPath()
    {
        var line = ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing());

        line.Should().StartWith("codeably did not start: there is no config file at '/app/config/codeably.yml' (the default path)")
            .And.Contain("set CONFIG_PATH").And.Contain("sign-in off").And.Contain("empty file");
    }

    [Theory]
    [InlineData("CONFIG_PATH")]
    [InlineData("--config")]
    public void Refusal_NamedMissingFile_SaysWhoNamedIt(string namedBy) =>
        ConfigFileRequirement.Refusal("/etc/x/codeably.yml", namedBy, Existing())
            .Should().Contain($"'/etc/x/codeably.yml' (the path {namedBy} names)");

    [Fact]
    public void Refusal_AgentsmithYmlBeside_SaysToRenameIt() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing("/app/config/agentsmith.yml"))
            .Should().EndWith("There is an agentsmith.yml in /app/config: codeably reads only codeably.yml, so rename it.");

    [Fact]
    public void Refusal_FileExists_IsNull() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing("/app/config/codeably.yml"))
            .Should().BeNull();

    [Fact]
    public void Refusal_MigrateWithConfigOption_ChecksThatFile() =>
        ConfigFileRequirement.Refusal(["database", "migrate", "--config", "/definitely/missing/codeably.yml"])
            .Should().Contain("'/definitely/missing/codeably.yml' (the path --config names)");

    /// <summary>The documented way to run on the built-in defaults: CONFIG_PATH names an empty file.</summary>
    [Fact]
    public void BootstrapConfigReader_EmptyFile_YieldsDefaultsWithoutFinding()
    {
        var path = Path.Combine(Path.GetTempPath(), $"codeably-empty-{Guid.NewGuid():N}.yml");
        File.WriteAllText(path, string.Empty);
        try
        {
            var findings = new StartupFindings();
            var config = new BootstrapConfigReader(new FixedLocation(path), new RawConfigYaml(),
                new AuthEnvironmentOverlay(), new PersistenceEnvironmentOverlay(), findings).Read();

            config.Persistence.Provider.Should().Be(BootstrapConfig.Default().Persistence.Provider);
            findings.All.Should().NotContain(f => f.Subsystem == StartupSubsystems.ConfigFile);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed record FixedLocation(string ConfigPath) : IConfigStoreLocation;
}
