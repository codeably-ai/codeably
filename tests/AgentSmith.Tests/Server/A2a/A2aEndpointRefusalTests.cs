using System.Net;
using System.Text.Json.Nodes;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aEndpointTests;
using static AgentSmith.Tests.Server.A2a.A2aRig;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: what SendMessage refuses or decides — a file part is a content type not taken, a decide data part
/// decides the draft through the message route, and the message route's refusals map: the secret guard's 422 to invalid
/// params with its sentence, never the text; a 409 naming a leader to UnsupportedOperation with the task CANCELED; the
/// PoC chat's 409 to TaskNotFound.
/// </summary>
public sealed class A2aEndpointRefusalTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task Send_AFilePart_IsContentTypeNotSupported()
    {
        Open("d-1");

        Code(await _rig.CallAsync("SendMessage", new
        {
            message = new { messageId = "m", role = "ROLE_USER", parts = new[] { new { url = "https://example.test/a.pdf" } }, taskId = "d-1" },
        })).Should().Be(-32005);
    }

    [Fact]
    public async Task Send_ADecideDataPart_DecidesTheDraftThroughTheMessageRoute()
    {
        var routes = Open("d-1");
        routes.OnPost = (r, _) => r.Notice("Filed ALPHA-12.");

        var task = await _rig.SendMessageAsync(new
        {
            message = new
            {
                messageId = "m", role = "ROLE_USER", taskId = "d-1",
                parts = new[] { new { data = new { decide = new { proposalId = "p-7", decision = "approve" } } } },
            },
        });

        var post = routes.Posts.Single();
        (post["text"]!.GetValue<string>(), post["proposalId"]!.GetValue<string>()).Should().Be(("approve", "p-7"));
        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
    }

    [Fact]
    public async Task Send_TheSecretGuardsRefusal_IsInvalidParamsWithItsSentenceNeverTheText()
    {
        Open("d-1");
        _rig.Routes.Refusal = (HttpStatusCode.UnprocessableEntity, new JsonObject { ["error"] = "The message holds an API key." }, null);

        var error = (await _rig.CallAsync("SendMessage", A2aRig.Text("my key sk-live-123", taskId: "d-1")))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error.ToJsonString().Should().Contain("The message holds an API key.").And.NotContain("sk-live-123");
    }

    [Fact]
    public async Task Send_A409NamingALeader_IsUnsupportedAndTheTaskThenReadsCanceled()
    {
        Open("d-1");
        _rig.Routes.Refusal = (HttpStatusCode.Conflict, new JsonObject { ["error"] = "Led in the dashboard.", ["leader"] = "person" },
            routes => routes.LedBy = "person");

        var error = (await _rig.CallAsync("SendMessage", A2aRig.Text("Hi", taskId: "d-1")))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32004);
        error["data"]![0]!["metadata"]!["state"]!.GetValue<string>().Should().Be("TASK_STATE_CANCELED");
        State((await _rig.CallAsync("GetTask", new { id = "d-1" }))["result"]!.AsObject()).Should().Be("TASK_STATE_CANCELED");
    }

    [Fact]
    public async Task Send_APocChat409_IsTaskNotFound()
    {
        Open("d-1");
        _rig.Routes.Refusal = (HttpStatusCode.Conflict, new JsonObject { ["error"] = "Someone else is writing.", ["holder"] = "x" }, null);

        Code(await _rig.CallAsync("SendMessage", A2aRig.Text("Hi", taskId: "d-1"))).Should().Be(-32001);
    }

    private FakeDialogRoutes Open(string id) => _rig.Opened(id);
}
