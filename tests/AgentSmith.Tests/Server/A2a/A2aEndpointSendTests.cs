using System.Net;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aEndpointTests;
using static AgentSmith.Tests.Server.A2a.A2aRig;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: SendMessage over the faked conversation routes — it opens on metadata.project or the only project
/// as the agent surface and waits until open, continues by taskId, answers against where its message landed, waits for
/// it to land even when returning at once, spends one budget, and answers a task whatever the filed-work read does.
/// </summary>
public sealed class A2aEndpointSendTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task Send_MetadataProject_OpensThereAsTheAgentSurface()
    {
        _rig.Routes.OnNew = routes => routes.OnPost = (r, _) => r.Transcript.Add(("assistant", "Which screens?"));

        var task = await _rig.SendMessageAsync(new { message = Message("Add a dark mode"), metadata = new { project = "BETA" } });

        var conversation = _rig.Routes.Conversations.Values.Single();
        var post = conversation.Routes.Posts.Single();
        (post["project"]!.GetValue<string>(), post["text"]!.GetValue<string>()).Should().Be(("beta", "Add a dark mode"));
        conversation.Routes.Nonces.Single().Should().Be(_rig.Nonce.Value, "the turn it starts is an agent's");
        task["id"]!.GetValue<string>().Should().Be(conversation.Id).And.MatchRegex("^d-[0-9a-f]{16}$");
        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
        task["status"]!["message"]!["parts"]![0]!["text"]!.GetValue<string>().Should().Be("Which screens?");
    }

    [Fact]
    public async Task Send_NoProjectNamed_OpensOnTheCallersOnlyOne()
    {
        _rig.Routes.Projects = ["alpha"];
        _rig.WaitSeconds = 0;

        await _rig.SendMessageAsync(A2aRig.Text("Add a dark mode"));

        _rig.Routes.Conversations.Values.Single().Routes.Posts.Single()["project"]!.GetValue<string>().Should().Be("alpha");
    }

    [Theory]
    [InlineData("gamma", "There is no project gamma")]
    [InlineData(null, "metadata.project")]
    public async Task Send_AnUnknownOrUnnamedProject_IsRefusedNamingTheAllowed(string? project, string says)
    {
        var error = (await _rig.CallAsync("SendMessage", new { message = Message("Hi"), metadata = new { project } }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error["message"]!.GetValue<string>().Should().Contain(says).And.Contain("alpha, beta");
        _rig.Routes.Conversations.Values.SelectMany(c => c.Routes.Posts).Should().BeEmpty();
    }

    [Fact]
    public async Task Send_ANonBlockingOpen_IsFoundByGetTaskAtOnce()
    {
        _rig.Routes.OnNew = routes => routes.StoresLate = true;

        var task = await _rig.SendMessageAsync(new { message = Message("Hi"), metadata = new { project = "alpha" },
            configuration = new { returnImmediately = true } });

        var got = await _rig.CallAsync("GetTask", new { id = task["id"]!.GetValue<string>() });
        got["result"]!["id"]!.GetValue<string>().Should().Be(task["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task Send_ARefusedOpen_ReadsSubmittedThenNotFound()
    {
        _rig.WaitSeconds = 0;
        _rig.Routes.OnNew = routes => routes.NeverOpens = true;

        var task = await _rig.SendMessageAsync(new { message = Message("Hi"), metadata = new { project = "alpha" } });

        State(task).Should().Be("TASK_STATE_SUBMITTED");
        Code(await _rig.CallAsync("GetTask", new { id = task["id"]!.GetValue<string>() })).Should().Be(-32001);
    }

    [Fact]
    public async Task Send_ATaskId_ContinuesTheConversation()
    {
        var routes = Open("d-1");
        routes.OnPost = (r, _) => r.Transcript.Add(("assistant", "Got it."));

        var task = await _rig.SendMessageAsync(A2aRig.Text("Settings only", taskId: "d-1"));

        routes.Posts.Single()["dialogId"]!.GetValue<string>().Should().Be("d-1");
        routes.Posts.Single().ContainsKey("project").Should().BeFalse();
        task["status"]!["message"]!["parts"]!.AsArray().Select(p => p!["text"]!.GetValue<string>()).Should().Equal("Got it.");
    }

    [Fact]
    public async Task Send_DifferingTaskAndContextIds_AreRefused() =>
        Code(await _rig.CallAsync("SendMessage", A2aRig.Text("Hi", taskId: "d-1", contextId: "d-2"))).Should().Be(-32602);

    [Fact]
    public async Task Send_ReturnImmediatelyOnAContinuedConversation_AnswersWorkingNotThePreviousReply()
    {
        Open("d-1").OnPost = (r, _) => r.Computing = true;

        var task = await _rig.SendMessageAsync(new
        {
            message = new { messageId = "m", role = "ROLE_USER", parts = new[] { new { text = "And the footer?" } }, taskId = "d-1" },
            configuration = new { returnImmediately = true },
        });

        State(task).Should().Be("TASK_STATE_WORKING");
        task["status"]!["message"].Should().BeNull("the earlier reply answered an earlier message");
    }

    [Fact]
    public async Task Send_PastTheWait_AnswersWorkingNamingTheValueAndTheKey()
    {
        _rig.WaitSeconds = 1;
        Open("d-1").OnPost = (r, _) => r.Computing = true;

        var task = await _rig.SendMessageAsync(A2aRig.Text("Go on", taskId: "d-1"));

        State(task).Should().Be("TASK_STATE_WORKING");
        task["status"]!["message"]!["parts"]![0]!["text"]!.GetValue<string>()
            .Should().Contain("waited 1 seconds (dialogue.a2a_wait_seconds)").And.Contain("300 seconds").And.Contain("GetTask");
    }

    [Fact]
    public async Task Send_OneBudget_CoversTheOpenAndTheSettle()
    {
        _rig.WaitSeconds = 1;
        _rig.Routes.OnNew = routes =>
        {
            routes.StoresLate = true;
            routes.OnPost = (r, _) => r.Computing = true;
        };

        var task = await _rig.SendMessageAsync(new { message = Message("Hi"), metadata = new { project = "alpha" } });

        State(task).Should().Be("TASK_STATE_WORKING");
        _rig.Routes.Conversations.Values.Single().Routes.Reads.Should().BeLessThanOrEqualTo(4,
            "the wait for the open spent the budget, so the wait for the turn reads once — not a second second of polls");
    }

    [Fact]
    public async Task Send_ReturnImmediately_WaitsUntilTheMessageLanded_SoGetTaskReadsItsState()
    {
        var routes = Open("d-1");
        routes.StoresLate = true;
        routes.OnPost = (r, _) => r.Computing = true;

        var answered = await _rig.SendMessageAsync(new
        {
            message = new { messageId = "m", role = "ROLE_USER", parts = new[] { new { text = "And the footer?" } }, taskId = "d-1" },
            configuration = new { returnImmediately = true },
        });

        answered["history"]!.AsArray()[^1]!["parts"]![0]!["text"]!.GetValue<string>()
            .Should().Be("And the footer?", "the answer was read once the message was in the conversation");
        var task = (await _rig.CallAsync("GetTask", new { id = "d-1" }))["result"]!.AsObject();
        State(task).Should().Be("TASK_STATE_WORKING", "the message is in, so the earlier reply answered an earlier message");
        task["status"]!["message"].Should().BeNull();
    }

    [Fact]
    public async Task Send_AConversationDeletedWhileTheCallWaits_IsNotFound()
    {
        _rig.Routes.OnNew = routes =>
        {
            routes.OnPost = (r, _) => r.Computing = true;
            routes.OnRead = r => { if (r.Reads >= 3) r.Open = false; }; // opened, then deleted before the turn answered
        };

        Code(await _rig.CallAsync("SendMessage", new { message = Message("Hi"), metadata = new { project = "alpha" } }))
            .Should().Be(-32001);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Send_TheFiledWorkReadFailing_AnswersTheTaskWithoutArtifacts(HttpStatusCode status)
    {
        Open("d-1").OnPost = (r, _) => r.Transcript.Add(("assistant", "Got it."));
        _rig.Routes.FiledWorkStatus = status;

        var task = await _rig.SendMessageAsync(A2aRig.Text("Settings only", taskId: "d-1"));

        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
        task.ContainsKey("artifacts").Should().BeFalse();
    }

    private FakeDialogRoutes Open(string id) => _rig.Opened(id);
}
