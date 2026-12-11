using AgentSmith.Application.Services.Loop;
using AgentSmith.Contracts.Commands;
using AgentSmith.Tests.Handlers;
using FluentAssertions;
using Microsoft.Extensions.AI;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: api_request joins the scan master of a run with a live target — not a scan without one,
/// and not a coding master.</summary>
public sealed class ApiRequestSurfaceTests
{
    [Fact]
    public async Task ApiRequest_JoinsOnlyTheScanMasterOfARunWithATarget()
    {
        (await Tools("api-security-master", "observation", withTarget: true)).Should().Contain("api_request");
        (await Tools("security-master", "observation", withTarget: false)).Should().NotContain("api_request");
        (await Tools("coding-agent-master", null, withTarget: true)).Should().NotContain("api_request");
    }

    // 2026-12-10-5c2e: http_request sends any method to any URL from the sandbox; on a run with a target api_request,
    // bound to it, takes its place.
    [Fact]
    public async Task HttpRequest_LeavesTheScanMasterOfARunWithATarget()
    {
        (await Tools("api-security-master", "observation", withTarget: true)).Should().NotContain("http_request");
        (await Tools("security-master", "observation", withTarget: false)).Should().Contain("http_request");
    }

    private static async Task<IReadOnlyList<string>> Tools(string master, string? schema, bool withTarget)
    {
        var loop = new CapturingLoop();
        var context = MasterHandlerFixture.BuildContext(master);
        if (withTarget) context.Pipeline.Set(ContextKeys.ApiTarget, ApiProbeDoubles.Target);
        await MasterHandlerFixture.Build(loop, new MasterHandlerFixture.StubPromptCatalog(master, "body"), schema, 0,
                subAgents: new MasterHandlerFixture.StubSubAgentRunner())
            .ExecuteAsync(context, CancellationToken.None);
        return loop.Names;
    }

    private sealed class CapturingLoop : IAgenticLoopRunner
    {
        public IReadOnlyList<string> Names { get; private set; } = [];

        public Task<AgenticLoopResult> RunAsync(AgenticLoopRequest request, CancellationToken cancellationToken)
        {
            if (Names.Count == 0) Names = [.. request.Tools!.OfType<AIFunction>().Select(t => t.Name)];
            return Task.FromResult(new AgenticLoopResult(
                new ChatResponse(new ChatMessage(ChatRole.Assistant, "[]"))
                { Usage = new UsageDetails { InputTokenCount = 1, OutputTokenCount = 1 } }, TimeSpan.FromSeconds(1)));
        }
    }
}
