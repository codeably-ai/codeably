using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Events;
using AgentSmith.Infrastructure.Core.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration;

/// <summary>
/// 2026-12-09-d143a: the design partner's turn has a model role of its own, spec_writing, which follows primary
/// while unset; a PoC conversation's turn and every other master stay on primary.
/// </summary>
public sealed class SpecWritingRoleTests
{
    private static AgentConfig Agent(ModelRegistryConfig models) => new()
    {
        Type = "openai",
        Catalog = new Dictionary<string, CatalogModel>
        {
            ["big"] = new() { Model = "gpt-5.6", MaxTokens = 16000, Tier = ModelTier.Strong },
            ["writer"] = new() { Model = "claude-opus", MaxTokens = 32000, Tier = ModelTier.Strong },
        },
        Models = models,
    };

    [Fact]
    public void For_SpecWritingUnset_FollowsPrimary() =>
        new ModelRoleChain(Agent(new() { Primary = new() { Use = "big" } })).For(TaskType.SpecWriting)
            .Model.Should().Be("gpt-5.6");

    [Fact]
    public void For_SpecWritingSet_AnswersItsEntry_AndLeavesPrimary()
    {
        var chain = new ModelRoleChain(Agent(new() { Primary = new() { Use = "big" }, SpecWriting = new() { Use = "writer" } }));

        chain.For(TaskType.SpecWriting).Model.Should().Be("claude-opus");
        chain.For(TaskType.Primary).Model.Should().Be("gpt-5.6");
    }

    // 2026-12-09-d143b: the master loop's role comes from its use in ModelRoleUses.
    [Theory]
    [InlineData(PipelinePresets.SpecDialogName, false, "design-turn", TaskType.SpecWriting)]
    [InlineData(PipelinePresets.PocBuildName, false, "poc-build-turn", TaskType.Primary)]
    [InlineData("pr-review", true, "scan-master", TaskType.Primary)]
    [InlineData("code", false, "coding-master", TaskType.Primary)]
    [InlineData(null, false, "coding-master", TaskType.Primary)]
    public void MasterOf_OnlyTheDesignTurn_WritesSpecsOnItsRole(string? pipeline, bool observation, string use, TaskType role)
    {
        var master = ModelRoleUses.MasterOf(pipeline, observation);

        master.Id.Should().Be(use);
        master.Role.Should().Be(role);
    }

    [Fact]
    public void Yaml_SpecWritingRole_LoadsIntoTheRegistry()
    {
        var path = Path.Combine(Path.GetTempPath(), $"spec-writing-{Guid.NewGuid():N}.yml");
        File.WriteAllText(path, """
            agents:
              openai:
                type: OpenAI
                model: gpt-5.6
                catalog:
                  big: { model: gpt-5.6 }
                  writer: { model: gpt-5.6-pro }
                models:
                  primary: { use: big }
                  spec_writing: { use: writer }
            secrets: { token: x }
            repos:
              app: { type: GitHub, url: https://github.com/example/app, auth: token }
            trackers:
              app: { type: GitHub, url: https://github.com/example/app, auth: token }
            projects:
              app: { agent: openai, tracker: app, repos: [app], pipeline: code }
            """);
        try
        {
            var loader = new YamlConfigurationLoader(new RawConfigMaterializer(new ProjectConfigNormalizer(),
                new EffectiveTriggerBuilder(), new DeploymentDefaultsApplier(), new ConfigCatalogResolver(),
                new AgentSmithPaths()), new NoOpSystemEventPublisher());
            var agent = loader.LoadConfig(path).Projects["app"].Agent;

            agent.Models!.SpecWriting!.Use.Should().Be("writer");
            new ModelRoleChain(agent).For(TaskType.SpecWriting).Model.Should().Be("gpt-5.6-pro");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ModelRoleSlots_SpecWriting_IsKeyedAndNeedsAStrongModel()
    {
        var slot = ModelRoleSlots.For(TaskType.SpecWriting);

        slot.Key.Should().Be("specWriting");
        slot.NeedsStrong.Should().BeTrue();
    }
}
