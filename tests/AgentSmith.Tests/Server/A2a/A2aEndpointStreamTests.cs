using System.Text.Json.Nodes;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aStreamFrames;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: SendStreamingMessage and SubscribeToTask on POST /api/a2a — text/event-stream with no-transform and
/// X-Accel-Buffering headers, JSON-RPC envelopes carrying the request id, keepalive comments; a send streamed to its
/// reply, a returnImmediately send followed by a subscription, a subscription that waits on INPUT_REQUIRED or closes idle
/// there, and the refusals that stay plain JSON-RPC errors: -32004 for a canceled task, -32001 for an unknown one.
/// </summary>
public sealed class A2aEndpointStreamTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task SendStreaming_StreamsTheTurnFromTheSendToItsReply()
    {
        var routes = _rig.Opened("d-1");
        routes.OnPost = (r, _) => r.Computing = true;
        routes.OnRead = r => { if (r.Reads == 4) Reply(r, "Footer too."); };

        var (body, response) = await _rig.StreamAsync("SendStreamingMessage", A2aRig.Text("And the footer?", taskId: "d-1"));

        response.ContentType.Should().Be("text/event-stream");
        response.Headers.CacheControl.ToString().Should().Be("no-cache, no-transform");
        response.Headers["X-Accel-Buffering"].ToString().Should().Be("no");
        Data(body).Should().AllSatisfy(e => (e["jsonrpc"]!.GetValue<string>(), e["id"]!.GetValue<string>()).Should().Be(("2.0", "s-7")));
        Data(body).Select(Said).Should().Equal("WORKING", "INPUT_REQUIRED: Footer too.");
    }

    [Fact]
    public async Task Subscribe_AfterAReturnImmediatelySend_FollowsTheTurn()
    {
        var routes = _rig.Opened("d-1");
        routes.OnPost = (r, _) => r.Computing = true;
        await _rig.SendMessageAsync(new { message = Message("And the footer?", "d-1"), configuration = new { returnImmediately = true } });
        var subscribed = routes.Reads;
        routes.OnRead = r => { if (r.Reads == subscribed + 3) Reply(r, "Footer too."); };

        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        Data(body).Select(Said).Should().Equal("WORKING", "INPUT_REQUIRED: Footer too.");
    }

    [Fact]
    public async Task Subscribe_OnInputRequired_WaitsForTheTranscriptToGrowThenFollowsThatTurn()
    {
        _rig.Opened("d-1").OnRead = r =>
        {
            if (r.Reads == 4) Ask(r, "And the footer?");
            if (r.Reads == 6) Reply(r, "Footer too.");
        };

        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        Data(body).Select(Said).Should().Equal("INPUT_REQUIRED: Which screens?", "WORKING", "INPUT_REQUIRED: Footer too.");
    }

    [Fact]
    public async Task Subscribe_IdleOnInputRequired_ClosesWithNoWorkingUpdate()
    {
        _rig.WaitSeconds = 3;
        _rig.Opened("d-1");

        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        Data(body).Select(Said).Should().Equal("INPUT_REQUIRED: Which screens?");
    }

    [Fact]
    public async Task Subscribe_ASilentTurn_SendsKeepalivesThenClosesIdle()
    {
        _rig.WaitSeconds = 31;
        var routes = _rig.Opened("d-1");
        Ask(routes, "And the footer?");

        var (body, response) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        (response.ContentType, response.Headers.CacheControl.ToString(), response.Headers["X-Accel-Buffering"].ToString())
            .Should().Be(("text/event-stream", "no-cache, no-transform", "no"));
        Keepalives(body).Should().Be(2, "one every 15 s of silence: " + body);
        var said = Data(body).Select(Said).ToList();
        said[0].Should().Be("WORKING", "the newest message is the caller's, so the earlier reply is not its answer");
        said[^1].Should().Contain("No change for 31 seconds").And.Contain("SubscribeToTask");
    }

    [Fact]
    public async Task Subscribe_TheRequestAborted_EndsTheStreamQuietly()
    {
        Ask(_rig.Opened("d-1"), "And the footer?");
        using var aborted = new CancellationTokenSource();
        _rig.Clock.OnPoll = poll => { if (poll == 2) aborted.Cancel(); };

        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" }, aborted.Token);

        Data(body).Select(Said).Should().Equal("WORKING");
        _rig.Logger.Lines.Should().BeEmpty("a client going away is no error");
    }

    [Fact]
    public async Task Subscribe_ACanceledTask_IsUnsupportedOperation()
    {
        _rig.Opened("d-1").LedBy = "person";

        var (body, response) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        response.ContentType.Should().StartWith("application/json");
        JsonNode.Parse(body)!["error"]!["code"]!.GetValue<int>().Should().Be(-32004);
    }

    [Fact]
    public async Task Subscribe_AnUnknownTask_IsTaskNotFound()
    {
        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-404" });

        JsonNode.Parse(body)!["error"]!["code"]!.GetValue<int>().Should().Be(-32001);
    }

    private static object Message(string text, string taskId) =>
        new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text } }, taskId };

    private static void Ask(FakeDialogRoutes routes, string text)
    {
        routes.Computing = true;
        routes.Transcript.Add(("user", text));
    }

    private static void Reply(FakeDialogRoutes routes, string text)
    {
        routes.Computing = false;
        routes.Transcript.Add(("assistant", text));
    }
}
