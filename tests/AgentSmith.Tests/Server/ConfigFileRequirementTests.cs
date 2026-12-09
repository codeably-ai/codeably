using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;

namespace AgentSmith.Tests.Server;

/// <summary>2026-12-08-6bf4: a missing config file stops the server and migrate with one line that says where it looked.</summary>
public sealed class ConfigFileRequirementTests
{
    private static Func<string, ConfigFileState> Existing(params string[] files) =>
        path => files.Contains(path) ? ConfigFileState.Present : ConfigFileState.Missing;

    private static Func<string, string?> Env(params (string Name, string Value)[] set) =>
        name => set.FirstOrDefault(v => v.Name == name).Value;

    private static readonly Func<string, string?> NoEnv = Env();

    [Fact]
    public void Refusal_FileMissingAtDefault_NamesPathAndConfigPath()
    {
        var line = ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing(), NoEnv);

        line.Should().StartWith("codeably did not start: there is no config file at '/app/config/codeably.yml' (the default path)")
            .And.Contain("set CONFIG_PATH").And.Contain("sign-in off").And.Contain("empty file");
    }

    [Theory]
    [InlineData("CONFIG_PATH")]
    [InlineData("--config")]
    public void Refusal_NamedMissingFile_SaysWhoNamedIt(string namedBy) =>
        ConfigFileRequirement.Refusal("/etc/x/codeably.yml", namedBy, Existing(), NoEnv)
            .Should().Contain($"'/etc/x/codeably.yml' (the path {namedBy} names)");

    [Fact]
    public void Refusal_AgentsmithYmlBeside_SaysToRenameIt() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing("/app/config/agentsmith.yml"), NoEnv)
            .Should().EndWith("There is an agentsmith.yml in /app/config: codeably reads only codeably.yml, so rename it.");

    [Fact]
    public void Refusal_FileExists_IsNull() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing("/app/config/codeably.yml"), NoEnv)
            .Should().BeNull();

    [Fact]
    public void Refusal_MigrateWithConfigOption_ChecksThatFile() =>
        ConfigFileRequirement.Refusal(["database", "migrate", "--config", "/definitely/missing/codeably.yml"])
            .Should().Contain("'/definitely/missing/codeably.yml' (the path --config names)");

    [Fact]
    public void Refusal_EnvOnlyPersistence_Starts() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing(),
                Env(("CODEABLY_PERSISTENCE_PROVIDER", "postgresql"), ("CODEABLY_PERSISTENCE_CONNECTION", "Host=db")))
            .Should().BeNull();

    [Fact]
    public void Refusal_EnvOnlyAuth_Starts() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing(),
                Env(("CODEABLY_AUTH_AUTHORITY", "https://login.example/tenant")))
            .Should().BeNull();

    [Fact]
    public void Refusal_HalfPersistencePairOnly_StillRefuses() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, Existing(),
                Env(("CODEABLY_PERSISTENCE_PROVIDER", "postgresql")))
            .Should().Contain("there is no config file").And.Contain("CODEABLY_PERSISTENCE_PROVIDER with CODEABLY_PERSISTENCE_CONNECTION");

    [Fact]
    public void Refusal_DirectoryAtPath_SaysItIsADirectory() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", null, _ => ConfigFileState.Directory, NoEnv)
            .Should().StartWith("codeably did not start: '/app/config/codeably.yml' (the default path) is a directory, not a config file");

    [Fact]
    public void Refusal_UnreachableDirectory_SaysItCannotBeReached() =>
        ConfigFileRequirement.Refusal("/app/config/codeably.yml", "CONFIG_PATH", _ => ConfigFileState.Unreachable, NoEnv)
            .Should().Contain("cannot be reached").And.Contain("'/app/config'");

    [Fact]
    public void Inspect_RealDirectory_IsDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"codeably-dir-{Guid.NewGuid():N}.yml");
        Directory.CreateDirectory(path);
        try
        {
            ConfigFileRequirement.Inspect(path).Should().Be(ConfigFileState.Directory);
            ConfigFileRequirement.Inspect(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.yml"))
                .Should().Be(ConfigFileState.Missing);
        }
        finally
        {
            Directory.Delete(path);
        }
    }

    [Fact]
    public void GivenPath_EmptyConfigValue_IsEmptyAndRefusedAsMissing()
    {
        string[] args = ["database", "migrate", "--config="];

        DatabaseMigrateMode.GivenPath(args).Should().BeEmpty();
        ConfigFileRequirement.Refusal(DatabaseMigrateMode.GivenPath(args)!, "--config", ConfigFileRequirement.Inspect, NoEnv)
            .Should().Contain("there is no config file at '' (the path --config names)");
    }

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
