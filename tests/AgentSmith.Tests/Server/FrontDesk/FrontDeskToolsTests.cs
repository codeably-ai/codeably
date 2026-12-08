using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Server.Services.FrontDesk;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.Server.ChatThreads;
using AgentSmith.Tests.Server.Mcp;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using Moq;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: the front desk's tools — the operator MCP tools labelled Read whose every route is a GET, called as
/// the linked person, each result masked and bounded; and open_conversation, the one act, through the thread opener.
/// </summary>
public sealed class FrontDeskToolsTests : IDisposable
{
    private static readonly ChatThread Thread = new("slack", "C1", "T1", "U1");
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task FrontDeskTools_ActToolOrNonGetBinding_IsNotOffered()
    {
        var catalog = new McpToolCatalog([.. OperatorCatalog.Composed().Tools.Select(Defined),
            Defined(new McpTool("post_read", "reads by POST", null, [], [new McpBinding(null, "POST", "/api/runs", [])]))]);
        var calls = new McpChatToolCalls(null!, catalog, Unenforced(), new McpToolSchema());
        var person = _rig.Link("U1", "alice");

        var offered = calls.ReadToolsFor(person).Select(t => t.Name).ToList();

        offered.Should().Contain("find").And.NotContain(["merge", "control_run", "work_it_out", "post_read"]);
        offered.Should().OnlyContain(name => catalog.Find(name)!.Effect == McpToolEffect.Read);
        (await calls.ReadAsync(person, "merge", new Dictionary<string, JsonElement>(), CancellationToken.None))
            .Should().Contain("no read tool", "an act asked for by name is refused without a call");
    }

    [Fact]
    public async Task FrontDeskTools_LargeResult_IsBounded()
    {
        _rig.Config.Dialogue.AdminResultMaxChars = 200;
        _rig.Tools.ReadTools.Add(new ChatReadTool("find", "Finds records.", JsonDocument.Parse("""{"type":"object"}""").RootElement));
        _rig.Tools.ReadAnswers["find"] = new string('x', 5_000);

        var result = await Tool("find").InvokeAsync(new AIFunctionArguments(), CancellationToken.None);

        Text(result).Length.Should().BeLessThan(500, "dialogue.admin_result_max_chars bounds every desk read");
        _rig.Tools.Reads.Should().ContainSingle().Which.Person.Should().BeSameAs(_rig.Linked["U1"]);
    }

    [Fact]
    public async Task FrontDeskTools_OpenConversation_LinksThroughOpener()
    {
        var result = await Tool("open_conversation").InvokeAsync(
            new AIFunctionArguments { ["project"] = "shop", ["ticket_id"] = "12" }, CancellationToken.None);

        Text(result).Should().Contain("shop").And.Contain("is open");
        var link = await _rig.Links().ForThreadAsync("slack", "T1", CancellationToken.None);
        link!.TicketId.Should().Be("12");
        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Person.Should().BeSameAs(_rig.Linked["U1"], "the conversation is opened as the person who wrote at the desk");
        call.Arguments["text"].Should().Be("let's talk about #12", "the person's own words open it, nothing the model wrote");
    }

    // 2026-12-08-1ff0: the admin conversation has its own tool; no project name stands for it.
    [Fact]
    public void FrontDeskTools_OpenAdminConversation_IsItsOwnToolAndNamesNoProject()
    {
        Tool("open_admin_conversation").Description.Should().Contain("configuration");
        Tool("open_conversation").Description.Should().NotContain(InstallationScope.Name).And.NotContain("configuration");
    }

    [Fact]
    public async Task FrontDeskTools_OpenAdminConversationOutsideADirectMessage_PointsThere()
    {
        _rig.LinkToken("U1", "alice", BuiltInRoles.Admin, PersonalTokenScopes.Assist);

        var result = await Tool("open_admin_conversation").InvokeAsync(new AIFunctionArguments(), CancellationToken.None);

        Text(result).Should().Be(new ChatThreadReplies().AdminInDirectMessage(), "the tool reaches the installation's own path");
        _rig.Tools.Calls.Should().BeEmpty();
    }

    /// <summary>2026-12-08-335a: a question about the configuration goes to the admin conversation too, since the desk
    /// holds no configuration read of its own.</summary>
    [Fact]
    public void FrontDeskTools_OpenAdminConversation_RoutesConfigurationQuestionsToTheInstallation()
    {
        Tool("open_admin_conversation").Description.Should().Contain("ask about the installation's own configuration")
            .And.Contain("want any configuration changed").And.Contain("read_project");
        Tool("open_conversation").Description.Should().NotContain(InstallationScope.Name, "2026-12-08-1ff0: no project name stands for it");
    }

    /// <summary>2026-12-08-db59: a ticket the tracker does not return opens nothing; the model gets the plain line.</summary>
    [Fact]
    public async Task FrontDeskTools_OpenConversationUnknownTicket_ReturnsTheLineAndLinksNothing()
    {
        var result = await Tool("open_conversation").InvokeAsync(
            new AIFunctionArguments { ["project"] = "shop", ["ticket_id"] = "999" }, CancellationToken.None);

        Text(result).Should().Contain("can't find ticket 999").And.Contain("didn't start a conversation");
        (await _rig.Links().ForThreadAsync("slack", "T1", CancellationToken.None)).Should().BeNull();
        _rig.Tools.Calls.Should().BeEmpty();
    }

    private AIFunction Tool(string name)
    {
        var person = _rig.Linked.TryGetValue("U1", out var linked) ? linked : _rig.Link("U1", "alice");
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.FrontDeskCaller, new FrontDeskCaller(person, Thread, "let's talk about #12"));
        var surface = new FrontDeskToolSurface(_rig.Tools, _rig.Opener(),
            new AdminReadMask(new SecretMasker(new LoadedSecretValues(new AgentSmithConfig()))), Settings());
        return surface.Tools(pipeline).OfType<AIFunction>().Single(t => t.Name == name);
    }

    private AdminReadSettings Settings()
    {
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(_rig.Config);
        return new AdminReadSettings(loader.Object, new ServerContext("codeably.yml"));
    }

    private static string Text(object? result) =>
        result is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString()! : result?.ToString() ?? string.Empty;

    private static IMcpToolDefinition Defined(McpTool tool) => new Definition(tool);

    private sealed record Definition(McpTool Tool) : IMcpToolDefinition;

    private static McpToolVisibility Unenforced()
    {
        var auth = new TokenAuthorityConfig { Enforce = false, NameClaim = "sub" };
        return new McpToolVisibility(ProjectScopeUnderTest.Access(auth), new McpRouteMetadata(new DefaultEndpointDataSource()));
    }
}
