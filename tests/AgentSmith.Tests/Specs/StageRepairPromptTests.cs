using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Specs;

/// <summary>
/// The spec prompt names every declared stage and the tool that runs it, and a repair pass
/// caused by a red stage does not claim an account that was never taken.
/// </summary>
public sealed class StageRepairPromptTests
{

    [Fact]
    public void SpecExecutionPrompt_StageRepair_NamesTheVerificationAndCarriesTheOutput()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.OutstandingCriteria, new List<string>
        {
            $"{StageRepair.ItemPrefix} shop-node test 'pnpm test' exited 1 (run at /work). Its output ends:\nFAIL src/app.test.ts",
        });

        var block = SpecExecutionPromptBlocks.OutstandingCriteria(pipeline);

        block.Should().Contain("The verification after your work ran red").And.Contain("FAIL src/app.test.ts");
    }

    [Fact]
    public void SpecExecutionPrompt_DeclaredStages_NamesRunGateStageAndEveryContextLabelPair()
    {
        var pipeline = Pipeline();
        pipeline.Set<IReadOnlyDictionary<string, string>>(ContextKeys.SandboxRepos,
            new Dictionary<string, string> { ["shop-dotnet"] = "shop", ["shop-node"] = "shop" });
        pipeline.Set<IReadOnlyDictionary<string, IReadOnlyList<RemoteContextDiscovery>>>(ContextKeys.SandboxContexts,
            new Dictionary<string, IReadOnlyList<RemoteContextDiscovery>>
            {
                ["shop-dotnet"] = [new("default", ".", "csharp", Verify: [new("build", "dotnet build"), new("test", "dotnet test")])],
                ["shop-node"] = [new("dashboard", "web", "typescript", Verify: [new("test", "pnpm --dir web test")])],
            });

        var prompt = Build(pipeline);

        prompt.Should().Contain(GateStageToolHost.Name).And.Contain("the stages of each repository whose branch")
            .And.Contain("not only your last edits").And.Contain("when unsure, run it")
            .And.Contain("- shop default/build").And.Contain("- shop default/test").And.Contain("- shop dashboard/test");
        prompt.Should().NotContain("verification runs exactly these", "verification skips a repository left unchanged");
    }

    /// <summary>2026-12-11-f9c6a: a guarded stage is listed with its globs, as verification reads them.</summary>
    [Fact]
    public void SpecExecutionPrompt_GuardedStage_IsListedWithItsGlobs()
    {
        var pipeline = Pipeline();
        pipeline.Set<IReadOnlyDictionary<string, string>>(ContextKeys.SandboxRepos,
            new Dictionary<string, string> { ["shop-node"] = "shop" });
        pipeline.Set<IReadOnlyDictionary<string, IReadOnlyList<RemoteContextDiscovery>>>(ContextKeys.SandboxContexts,
            new Dictionary<string, IReadOnlyList<RemoteContextDiscovery>>
            {
                ["shop-node"] = [new("dashboard", "web", "typescript", Verify:
                    [new("build", "pnpm build"), new("test", "pnpm test", WhenChanged: ["web/**", "package.json"])])],
            });

        var block = SpecExecutionPromptBlocks.DeclaredGate(pipeline);

        block.Should().Contain("- shop dashboard/build\n")
            .And.Contain("- shop dashboard/test (only when web/**, package.json changed)");
    }

    [Fact]
    public void SpecExecutionPrompt_NoDeclaredStage_RendersNoGateBlock()
    {
        var prompt = Build(Pipeline());

        prompt.Should().NotContain(GateStageToolHost.Name).And.NotContain("Declared gate stages");
        SpecExecutionPromptBlocks.DeclaredGate(Pipeline()).Should().BeEmpty();
    }

    private static PipelineContext Pipeline()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.CurrentSpec, new SpecDraft("2026-10-13-8762c", "goal", "spec: 2026-10-13-8762c", []));
        return pipeline;
    }

    private static string Build(PipelineContext pipeline) =>
        new SpecExecutionPromptFactory(new LoaderSeriesSettingsReader()).Build(pipeline,
            new Ticket(new TicketId("7"), "title", "body", null, "open", "test"),
            new Repository(new BranchName("agent-smith/7"), "/work"), ["shop-dotnet"], string.Empty, string.Empty);
}
