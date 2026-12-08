using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Tests.Server.ChatIdentity;
using AgentSmith.Tests.Server.ChatThreads;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-06-d153d: a chat front-desk turn through the REAL server composition — the message is admitted for a linked
/// person, the front-desk-turn pipeline runs on the installation with the embedded front-desk master, the model reads
/// through the person's MCP read tools, and its reply is posted to the asker privately (2026-12-07-dce3b). Only the chat platform, the person's
/// link and the MCP host are doubles.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class FrontDeskTurnTests : IDisposable
{
    private readonly ChatLinkRig _link = new();
    private readonly RecordingChatToolCalls _tools = new();
    private readonly RecordingThreadAdapter _slack = new("slack");

    public void Dispose() => _link.Dispose();

    [Fact]
    public async Task FrontDeskTurn_ReplyPostedToTheAskerPrivately()
    {
        _tools.ReadTools.Add(new ChatReadTool("find", "Finds tickets, runs and projects.",
            JsonDocument.Parse("""{"type":"object","properties":{"query":{"type":"string"}}}""").RootElement));
        _tools.ReadAnswers["find"] = """[{"ticket":"#12","title":"The parser drops comments","status":"open"}]""";
        await using var harness = AdminTurnRunnerTests.BuildHarness(Doubles);
        harness.ChatClient.EnqueueToolCall("find", """{"query":"parser"}""");
        harness.ChatClient.EnqueueText("Ticket #12 is open: the parser drops comments.");

        await using (var scope = harness.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IChatFrontDesk>().TakeAsync(
                new ChatThreadMessage("slack", "C1", "T1", "U1", "anything open about the parser?"), CancellationToken.None);

        _slack.Private.Should().ContainSingle().Which.Text.Should().Contain("#12"); // 2026-12-07-dce3b: to the asker only
        _slack.Posts.Should().ContainSingle().Which.Text.Should().NotContain("#12");
        _tools.Reads.Should().ContainSingle().Which.Tool.Should().Be("find");
        harness.ChatClient.CallMessages[0].First(m => m.Role == ChatRole.System).Text
            .Should().Contain(PipelinePresets.FrontDeskMaster, "the harness stubs every prompt by the name the turn asked for");
        harness.ChatClient.CallMessages[0].Should().Contain(m => m.Role == ChatRole.User && m.Text.Contains("anything open about the parser?"));
    }

    private void Doubles(IServiceCollection services)
    {
        services.RemoveAll<IChatToolCalls>().AddSingleton<IChatToolCalls>(_tools);
        services.RemoveAll<IChatThreadAdapter>().AddSingleton<IChatThreadAdapter>(_slack);
        var principals = new Mock<IChatPrincipals>();
        principals.Setup(p => p.OfAsync("slack", "U1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatPrincipal(ChatLinkState.Linked, _link.Person("alice")));
        services.RemoveAll<ChatThreadPerson>().AddScoped(sp => new ChatThreadPerson(principals.Object, Mock.Of<IChatLinkOffer>(),
            _link.Availability(), sp.GetRequiredService<ChatThreadAdapters>(), new ChatThreadReplies()));
    }
}
