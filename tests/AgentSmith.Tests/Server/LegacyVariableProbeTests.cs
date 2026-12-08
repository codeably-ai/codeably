using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server;

/// <summary>2026-12-08-6bf4: an AGENTSMITH_* variable left behind is named with its new name, and nothing more.</summary>
public sealed class LegacyVariableProbeTests
{
    [Fact]
    public async Task LegacyVariableProbe_OldNamesSet_AdvisoryFindingNamesEachReplacement()
    {
        var probe = new LegacyVariableProbe(NullLogger<LegacyVariableProbe>.Instance,
            () => ["PATH", "AGENTSMITH_AUTH_ENFORCE", "CODEABLY_TRACE", "AGENTSMITH_SECRET_MASTER_KEY"]);

        var finding = (await probe.ProbeAsync(default)).Should().ContainSingle().Subject;

        finding.Severity.Should().Be(StartupFindingSeverity.Advisory);
        finding.Subsystem.Should().Be(StartupSubsystems.ConfigFile);
        finding.Reason.Should().Contain("AGENTSMITH_AUTH_ENFORCE -> CODEABLY_AUTH_ENFORCE, "
            + "AGENTSMITH_SECRET_MASTER_KEY -> CODEABLY_SECRET_MASTER_KEY").And.NotContain("CODEABLY_TRACE");
    }

    [Theory]
    [InlineData("AGENTSMITH_SECRET_73686F70__NPM_TOKEN", "CODEABLY_REPO_SECRET_73686F70__NPM_TOKEN")]
    [InlineData("AGENTSMITH_SECRET_MASTER_KEY", "CODEABLY_SECRET_MASTER_KEY")]
    [InlineData("AGENTSMITH_AUTH_ENFORCE", "CODEABLY_AUTH_ENFORCE")]
    public void NewName_ScopedSecretsGetTheRepoPrefix(string oldName, string newName) =>
        LegacyVariableProbe.NewName(oldName).Should().Be(newName);

    [Fact]
    public async Task LegacyVariableProbe_NoOldNames_NoFinding() =>
        (await new LegacyVariableProbe(NullLogger<LegacyVariableProbe>.Instance, () => ["PATH", "CODEABLY_TRACE"])
            .ProbeAsync(default)).Should().BeEmpty();
}
