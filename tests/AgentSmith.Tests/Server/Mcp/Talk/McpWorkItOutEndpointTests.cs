using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: /api/mcp/work-it-out over the real composition on an enforcing server — it lists talk alone, needs
/// dialog.write (held in any one project), sends instructions at initialize, and a talk opens a conversation; the
/// operator and admin endpoints list what they listed before and send no instructions.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpWorkItOutEndpointTests(McpTalkFixture fixture) : IClassFixture<McpTalkFixture>
{
    private const string WorkItOut = McpWorkItOutHostExtensions.EndpointPath;

    [Fact]
    public async Task McpWorkItOut_ToolsList_IsTalkAlone()
    {
        (await McpWire.ToolNamesAsync(await SendAsync(McpWire.Request("tools/list", null, Bearer(AlphaTeam), WorkItOut))))
            .Should().Equal("talk");
    }

    [Fact]
    public async Task McpWorkItOut_AReadScopedToken_IsRefusedForWantOfDialogWrite()
    {
        var read = await TokenAsync("read");

        (await SendAsync(McpWire.Request("tools/list", null, read, WorkItOut))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(McpWire.Request("tools/list", null, read, "/api/mcp"))).StatusCode.Should().Be(HttpStatusCode.OK,
            "the operator endpoint still needs identity.read alone");
    }

    [Fact]
    public async Task McpWorkItOut_Initialize_SendsTheInstructions_TheOtherEndpointsNone()
    {
        (await InstructionsAsync(WorkItOut, Bearer(AlphaTeam))).Should().Be(TalkInstructions.Text);
        (await InstructionsAsync("/api/mcp", Bearer(AlphaTeam))).Should().BeNull();
        (await InstructionsAsync(McpAdminHostExtensions.EndpointPath, Bearer(Admins))).Should().BeNull();
    }

    [Fact]
    public async Task McpOperator_ToolsList_StillOffersWorkItOutAndNoTalk()
    {
        var names = await McpWire.ToolNamesAsync(await SendAsync(McpWire.ListTools(Bearer(AlphaTeam))));

        names.Should().Contain(["work_it_out", "send_message", "answer"]).And.NotContain("talk");
    }

    [Fact]
    public async Task McpTalk_AFirstCall_OpensAConversationOnTheProject()
    {
        var (text, isError) = await TalkAsync(new { message = "a widget", project = "alpha" });

        isError.Should().BeFalse(text);
        var conversation = text[(text.LastIndexOf("conversation: ", StringComparison.Ordinal) + 14)..];
        conversation.Should().MatchRegex("^d-[0-9a-f]{16}$");
        (await TestWaits.ReachedAsync(async () => await OpenSessionProjectAsync(conversation) == "alpha"))
            .Should().BeTrue("the first message opened a conversation in alpha on the id talk answered");
    }

    [Fact]
    public async Task McpTalk_AProjectOutsideTheCallersBindings_IsAnError()
    {
        var (text, isError) = await TalkAsync(new { message = "a widget", project = "beta" });

        isError.Should().BeTrue();
        text.Should().StartWith("There is no project beta you may open a conversation in");
    }

    private async Task<string?> InstructionsAsync(string endpoint, string bearer)
    {
        var result = await McpWire.ResultAsync(await SendAsync(McpWire.Request("initialize", new
        {
            protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "test", version = "1" },
        }, bearer, endpoint)));
        return result.TryGetProperty("instructions", out var instructions) ? instructions.GetString() : null;
    }

    private async Task<(string Text, bool IsError)> TalkAsync(object arguments) =>
        await McpWire.CallResultAsync(await SendAsync(
            McpWire.Request("tools/call", new { name = "talk", arguments }, Bearer(AlphaTeam), WorkItOut)));

    private async Task<string?> OpenSessionProjectAsync(string thread)
    {
        string? project = null;
        await fixture.SeedAsync(async db => project = await db.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.ThreadId == thread && s.IsOpen).Select(s => s.Project).FirstOrDefaultAsync());
        return project;
    }

    private async Task<string> TokenAsync(string scope)
    {
        var created = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/identity/tokens")
        {
            Content = JsonContent.Create(new { label = $"talk-{scope}", scope, days = 7 }),
            Headers = { Authorization = new("Bearer", Bearer(Admins)) },
        });
        return JsonNode.Parse(await created.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
    }

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => fixture.Server.Client.SendAsync(request);
}
