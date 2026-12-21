using AgentSmith.Application.Services.Investigation;
using AgentSmith.Contracts.Commands;
using AgentSmith.Tests.Handlers;
using AgentSmith.Tests.RunConnections;
using FluentAssertions;

namespace AgentSmith.Tests.Investigations;

/// <summary>2026-12-20-7534h, through the real master handler: a master whose output_schema is finding gets the read-only
/// Review surface with the run's connections, and its user prompt is the seeded question under the finding closing — not
/// the scan prompt.</summary>
public sealed class InvestigationSurfaceTests
{
    [Fact]
    public async Task AgenticMasterHandler_FindingSchema_GetsReviewSurfaceAndSeededQuestion()
    {
        var loop = new SurfaceCapturingLoop();
        var context = MasterHandlerFixture.BuildContext(PipelinePresets.InvestigationMaster);
        context.Pipeline.Set(ContextKeys.RunId, "run-7534h");
        context.Pipeline.Set(ContextKeys.ProjectName, "p");
        context.Pipeline.Set(ContextKeys.AgentId, "coder");
        context.Pipeline.Set(ContextKeys.InvestigationQuestion, "Why does checkout answer 500 since noon?");

        await MasterHandlerFixture.Build(loop, new MasterHandlerFixture.StubPromptCatalog(PipelinePresets.InvestigationMaster, "body"),
            "finding", connections: new ConnectionDoubles(ConnectionDoubles.Grafana()).Factory()).ExecuteAsync(context, CancellationToken.None);

        loop.MasterTools.Should().Contain("connection_call").And.Contain("read_file")
            .And.NotContain(["write_file", "edit_file", "ask_human"], "the Review surface is read-only");
        loop.UserPrompt.Should().StartWith("## The question\n\nWhy does checkout answer 500 since noon?")
            .And.Contain(InvestigationPrompt.Closing);
    }
}
