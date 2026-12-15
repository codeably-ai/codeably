using System.Text.Json.Nodes;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aStreamFrames;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: SendStreamingMessage's refusals before the 200 stay plain JSON-RPC errors; a stream that opens a new
/// conversation starts SUBMITTED or WORKING and follows it to its reply, and one whose conversation never opens closes
/// idle pointing to GetTask; a subscription waiting on INPUT_REQUIRED ends CANCELED when the page takes over or the
/// conversation closes.
/// </summary>
public sealed class A2aEndpointStreamSendTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task Refused_BeforeTheStream_ArePlainJsonRpcErrors()
    {
        _rig.Opened("d-led").LedBy = "person";

        (await RefusedAsync(A2aRig.Text("Hi", taskId: "d-led"))).Should().Be(-32004);
        (await RefusedAsync(A2aRig.Text("Hi", taskId: "d-404"))).Should().Be(-32001);
        (await RefusedAsync(new { message = A2aRig.Message("Hi"), metadata = new { project = "gamma" } })).Should().Be(-32602);
    }

    [Fact]
    public async Task ANewConversation_StartsWorkingAndIsFollowedToItsReply()
    {
        _rig.Routes.OnNew = routes =>
        {
            routes.OnPost = (r, _) => r.Computing = true;
            routes.OnRead = r => { if (r.Reads == 4) Reply(r); };
        };

        var (body, _) = await _rig.StreamAsync("SendStreamingMessage", new { message = A2aRig.Message("Add a dark mode"),
            metadata = new { project = "alpha" } });

        Data(body).Select(Said).Should().Equal("WORKING", "INPUT_REQUIRED: Which screens?");
    }

    [Fact]
    public async Task ANewConversationNotOpenYet_StartsSubmittedAndIsFollowedOnceItOpens()
    {
        _rig.WaitSeconds = 0;
        _rig.Routes.OnNew = routes =>
        {
            (routes.StoresLate, routes.OnPost) = (true, (r, _) => r.Computing = true);
            routes.OnRead = r => { if (r.Reads == 4) Reply(r); };
        };

        var (body, _) = await _rig.StreamAsync("SendStreamingMessage", new { message = A2aRig.Message("Add a dark mode"),
            metadata = new { project = "alpha" } });

        Data(body).Select(Said).Should().Equal("SUBMITTED", "INPUT_REQUIRED: Which screens?");
    }

    [Fact]
    public async Task AConversationThatNeverOpens_ClosesIdlePointingToGetTask()
    {
        _rig.WaitSeconds = 0;
        _rig.Routes.OnNew = routes => routes.NeverOpens = true;

        var (body, _) = await _rig.StreamAsync("SendStreamingMessage", new { message = A2aRig.Message("Hi"),
            metadata = new { project = "alpha" } });

        var said = Data(body).Select(Said).ToList();
        said[0].Should().Be("SUBMITTED");
        said[^1].Should().StartWith("WORKING: No change").And.Contain("GetTask").And.NotContain("SubscribeToTask");
    }

    [Theory]
    [InlineData(true, "CANCELED: A person took this conversation over")]
    [InlineData(false, "CANCELED: Conversation d-1 is not open any more")]
    public async Task Subscribe_WaitingOnInputRequired_EndsCanceledWhenThePageTakesOverOrItCloses(bool pageLeads, string expected)
    {
        _rig.Opened("d-1").OnRead = r =>
        {
            if (r.Reads != 3) return;
            if (pageLeads) r.LedBy = "person";
            else r.Open = false;
        };

        var (body, _) = await _rig.StreamAsync("SubscribeToTask", new { id = "d-1" });

        var said = Data(body).Select(Said).ToList();
        said.Should().HaveCount(2);
        said[0].Should().Be("INPUT_REQUIRED: Which screens?");
        said[1].Should().StartWith(expected);
    }

    private async Task<int> RefusedAsync(object parameters)
    {
        var (body, response) = await _rig.StreamAsync("SendStreamingMessage", parameters);
        response.ContentType.Should().StartWith("application/json");
        return JsonNode.Parse(body)!["error"]!["code"]!.GetValue<int>();
    }

    private static void Reply(FakeDialogRoutes routes)
    {
        routes.Computing = false;
        routes.Transcript.Add(("assistant", "Which screens?"));
    }
}
