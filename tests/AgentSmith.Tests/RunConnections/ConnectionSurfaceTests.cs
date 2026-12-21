using AgentSmith.Application.Prompts;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Tests.Handlers;
using FluentAssertions;

namespace AgentSmith.Tests.RunConnections;

/// <summary>2026-12-20-7534g, through the real master handler: a coding master gets connection_call over MCP and database
/// connections beside its other tools and stays within the cap; its children get none; an observation (scan) master gets
/// none; {ConnectionsSection} is a known token, bound to what answered.</summary>
public sealed class ConnectionSurfaceTests
{
    private const string Coding = "coding-agent-master";
    private static readonly string[] ConnectionTools = ["connection_call"];

    [Fact]
    public async Task CodingMaster_FullestConfiguration_WithMcpAndDatabase_AtMostTwentyUniqueTools()
    {
        var loop = new SurfaceCapturingLoop();
        await Handler(loop, Doubles(), maxSubAgents: 20).ExecuteAsync(Context(Coding, fullest: true), CancellationToken.None);

        loop.MasterTools.Should().OnlyHaveUniqueItems().And.HaveCountLessThanOrEqualTo(20).And.Contain(ConnectionTools);
    }

    [Fact]
    public async Task Compose_Children_HaveNoConnectionTools()
    {
        var loop = new SurfaceCapturingLoop(spawn: true);
        var children = new MasterHandlerFixture.StubSubAgentRunner();
        await MasterHandlerFixture.Build(loop, new MasterHandlerFixture.StubPromptCatalog(Coding, "body"), null, 20, subAgents: children,
            connections: Doubles().Factory()).ExecuteAsync(Context(Coding, fullest: false), CancellationToken.None);

        loop.MasterTools.Should().Contain(ConnectionTools);
        children.SeenContexts.Single().ChildTools.Select(t => t.Name).Should().NotContain(ConnectionTools);
    }

    [Fact]
    public async Task Compose_ObservationMaster_HasNoConnectionTools()
    {
        var d = Doubles();
        var loop = new SurfaceCapturingLoop();
        await MasterHandlerFixture.Build(loop, new MasterHandlerFixture.StubPromptCatalog("security-master", "body"), "observation",
            connections: d.Factory()).ExecuteAsync(Context("security-master", fullest: false), CancellationToken.None);

        loop.MasterTools.Should().NotContain(ConnectionTools);
        d.Clients.Verify(c => c.OpenAsync(Moq.It.IsAny<AgentSmith.Contracts.Models.ConfigStudio.McpServerEntity>(), Moq.It.IsAny<CancellationToken>()), Moq.Times.Never,
            "a scan master's input is untrusted; its connections are never opened");
    }

    [Fact]
    public async Task MasterPromptTokens_ConnectionsSection_IsBound()
    {
        MasterPromptTokens.All.Should().Contain(ConnectionsPromptSection.Token);
        var catalog = new MasterHandlerFixture.StubPromptCatalog(Coding, "before {ConnectionsSection} after");
        var seen = new PromptCapturingCatalog(catalog);
        await MasterHandlerFixture.Build(new SurfaceCapturingLoop(), seen, connections: Doubles().Factory())
            .ExecuteAsync(Context(Coding, fullest: false), CancellationToken.None);

        seen.Rendered.Should().Contain("- grafana (mcp, prod): logs and dashboards").And.NotContain("{ConnectionsSection}");
    }

    private static ConnectionDoubles Doubles() =>
        new(ConnectionDoubles.Grafana(), AgentSmith.Tests.DataAccess.DataLayerDoubles.Shop() with { ApprovedAgents = ["coder"] });

    private static AgentSmith.Application.Services.Handlers.AgenticMasterHandler Handler(SurfaceCapturingLoop loop, ConnectionDoubles d, int maxSubAgents) =>
        MasterHandlerFixture.Build(loop, new MasterHandlerFixture.StubPromptCatalog(Coding, "body"), null, maxSubAgents, connections: d.Factory());

    private static AgenticMasterContext Context(string master, bool fullest)
    {
        var context = MasterHandlerFixture.BuildContext(master);
        context.Pipeline.Set(ContextKeys.RunId, "run-7534g");
        context.Pipeline.Set(ContextKeys.ProjectName, "p");
        context.Pipeline.Set(ContextKeys.AgentId, "coder");
        if (!fullest) return context;
        context.Pipeline.Set(ContextKeys.ProjectConfig, new ResolvedProject
        {
            Name = "p", DesignSources = [new DesignSource("brand", DesignSourceVendor.Figma, "figma-token")],
            Sandbox = new SandboxConfig { Browser = new ProjectBrowserConfig { Enabled = true } },
        });
        context.Pipeline.Set(ContextKeys.CurrentSpec,
            new SpecDraft("2026-12-20-0000a", "read the logs", "spec: 2026-12-20-0000a\ngoal: read the logs\n", []));
        return context;
    }

    private sealed class PromptCapturingCatalog(AgentSmith.Contracts.Services.IPromptCatalog inner) : AgentSmith.Contracts.Services.IPromptCatalog
    {
        public string Rendered { get; private set; } = string.Empty;

        public string Get(string name) => inner.Get(name);

        public string Render(string name, IReadOnlyDictionary<string, string> tokens) => Rendered = inner.Render(name, tokens);
    }
}
