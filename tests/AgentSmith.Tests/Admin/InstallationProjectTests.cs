using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Exceptions;
using FluentAssertions;

namespace AgentSmith.Tests.Admin;

/// <summary>2026-11-17-f3a8a: the project a run on the installation executes against.</summary>
public sealed class InstallationProjectTests
{
    [Fact]
    public void Build_AdminTurn_RunsOnTheAdminAgent()
    {
        var config = Config("ops");

        var project = InstallationProject.Build(config, PipelinePresets.AdminTurnName);

        project.Name.Should().Be(InstallationScope.Name);
        project.Agent.Should().BeSameAs(config.Agents["ops"]);
        project.Repos.Should().ContainSingle();
    }

    [Fact]
    public void Build_ThemeRead_RunsOnTheAdminAgent_AndIsNoRoutablePreset()
    {
        var config = Config("ops");

        InstallationProject.Build(config, PipelinePresets.ThemeReadName).Agent.Should().BeSameAs(config.Agents["ops"]);
        PipelinePresets.RunsOnInstallation(PipelinePresets.ThemeReadName).Should().BeTrue();
        PipelinePresets.Routable.Should().NotContain(PipelinePresets.ThemeReadName);
    }

    // 2026-12-06-d153d: the chat front desk runs on the same agent, its turn an unroutable design turn with its master.
    [Fact]
    public void InstallationProject_FrontDeskTurn_CallsTheAdminAgent()
    {
        var config = Config("ops");

        InstallationProject.Build(config, PipelinePresets.FrontDeskTurnName).Agent.Should().BeSameAs(config.Agents["ops"]);
        PipelinePresets.RunsOnInstallation(PipelinePresets.FrontDeskTurnName).Should().BeTrue();
        PipelinePresets.Routable.Should().NotContain(PipelinePresets.FrontDeskTurnName);
        PipelinePresets.MasterFor(PipelinePresets.FrontDeskTurnName).Should().Be(PipelinePresets.FrontDeskMaster);
        PipelinePresets.RunKindOf(PipelinePresets.FrontDeskTurnName).Should().Be(AgentSmith.Contracts.Services.RegisteredRunKind.DesignTurn);
    }

    [Fact]
    public void Build_AMasterlessInstallationRun_NeedsNoAdminAgent()
    {
        var project = InstallationProject.Build(Config(null), "config");

        project.Agent.Should().NotBeNull();
    }

    [Theory]
    [InlineData(null, "names none")]
    [InlineData("ghost", "'ghost', which is not configured")]
    public void AdminAgent_UnsetOrUnknown_IsRefusedNamingTheKey(string? adminAgent, string reason)
    {
        var act = () => InstallationProject.AdminAgent(Config(adminAgent));

        act.Should().Throw<ConfigurationException>()
            .Which.Message.Should().Contain("dialogue.admin_agent").And.Contain(reason).And.Contain("ops");
    }

    [Fact]
    public void ProjectNameValidator_AProjectNamedLikeTheInstallation_IsBlocking()
    {
        var config = new AgentSmithConfig { Projects = { [InstallationScope.Name] = new ResolvedProject { Name = InstallationScope.Name } } };

        ProjectNameConfigValidator.Findings(config).Should().ContainSingle()
            .Which.Severity.Should().Be(StartupFindingSeverity.Blocking);
    }

    // 2026-12-08-1ff0: chat reads the word admin as the admin conversation, so such a project is out of chat's reach.
    [Fact]
    public void ProjectNameConfigValidator_ProjectNamedAdmin_IsAdvisory()
    {
        var config = new AgentSmithConfig { Projects = { ["Admin"] = new ResolvedProject { Name = "Admin" } } };

        ProjectNameConfigValidator.Findings(config).Should().ContainSingle()
            .Which.Should().Match<StartupFinding>(f => f.Severity == StartupFindingSeverity.Advisory
                && f.Reason.Contains("/spec admin") && f.Project == "Admin");
    }

    // 2026-12-08-1ff0: the word people use, mapped to the stored label; the label shown is codeably.
    [Theory]
    [InlineData("admin")]
    [InlineData("Admin")]
    [InlineData(" ADMIN ")]
    public void InstallationScope_FromWord_MapsAdminInAnyCase(string word) =>
        InstallationScope.FromWord(word).Should().Be(InstallationScope.Name);

    [Theory]
    [InlineData("shop")]
    [InlineData("administration")]
    [InlineData(null)]
    public void InstallationScope_FromWord_LeavesOtherNames(string? name) =>
        InstallationScope.FromWord(name).Should().Be(name);

    [Fact]
    public void InstallationScope_Label_IsCodeablyForTheInstallation()
    {
        InstallationScope.Label(InstallationScope.Name).Should().Be("codeably");
        InstallationScope.Label("shop").Should().Be("shop");
    }

    [Fact]
    public void Presets_AdminTurn_IsAKnownUnroutableDesignTurnWithItsMaster()
    {
        PipelinePresets.TryResolve(PipelinePresets.AdminTurnName).Should().NotBeNull();
        PipelinePresets.Routable.Should().NotContain(PipelinePresets.AdminTurnName);
        PipelinePresets.MasterFor(PipelinePresets.AdminTurnName).Should().Be(PipelinePresets.AdminAssistantMaster);
        PipelinePresets.RunKindOf(PipelinePresets.AdminTurnName).Should().Be(AgentSmith.Contracts.Services.RegisteredRunKind.DesignTurn);
    }

    private static AgentSmithConfig Config(string? adminAgent) => new()
    {
        Agents = { ["ops"] = new AgentConfig() },
        Dialogue = new DialogueGlobalConfig { AdminAgent = adminAgent },
    };
}
