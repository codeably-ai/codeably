using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: data_read is offered only over the database connections a piece of work was given that are
/// technical and approve the running agent — none, no tool; it answers what the data layer answers, masked.</summary>
public sealed class DataReadToolHostTests
{
    private static PipelineContext Pipeline(string agent = "builder")
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.RunId, "run-1");
        pipeline.Set(ContextKeys.ProjectName, "poc-ann");
        pipeline.Set(ContextKeys.AgentId, agent);
        pipeline.Set(ContextKeys.AgentProvider, "claude");
        return pipeline;
    }

    [Fact]
    public void Create_NoAssignedDatabase_OffersNoTool()
    {
        var d = new DataLayerDoubles();
        var factory = new DataReadToolHostFactory(d.Layer(), d.Store.Object);

        factory.Create(Pipeline(), [], 7).Should().BeNull();
        factory.Create(Pipeline("stranger") , [DataLayerDoubles.Connection], 7).Should().BeNull("an agent the connection does not approve gets no tool");
        d.Entity = d.Entity with { Type = ConnectionTypes.Mcp };
        factory.Create(Pipeline(), [DataLayerDoubles.Connection], 7).Should().BeNull();
    }

    [Fact]
    public async Task DataRead_Query_AnswersMaskedRows()
    {
        var d = new DataLayerDoubles();
        var host = new DataReadToolHostFactory(d.Layer(), d.Store.Object).Create(Pipeline(), [DataLayerDoubles.Connection], 7)!;

        var answer = await host.DataRead(DataLayerDoubles.Connection, "query", "public.orders");
        var described = await host.DataRead(DataLayerDoubles.Connection, "describe");

        answer.Should().Contain("\"***\"").And.NotContain("ann@example.test");
        described.Should().Contain("email (masked)");
        d.Sent!.Limit.Should().Be(200);
    }

    [Fact]
    public async Task DataRead_ConnectionNotGiven_IsRefusedBeforeTheLayer()
    {
        var d = new DataLayerDoubles();
        var host = new DataReadToolHostFactory(d.Layer(), d.Store.Object).Create(Pipeline(), [DataLayerDoubles.Connection], 7)!;

        (await host.DataRead("other", "describe")).Should().StartWith("Error:");
        d.Store.Verify(s => s.GetProjects(), Times.Never);
    }
}
