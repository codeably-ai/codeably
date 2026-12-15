using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a conversation read as a task from its view — SUBMITTED before it opens, WORKING while nothing
/// answered the caller's last message, INPUT_REQUIRED once a reply, a question, an offered draft (as a data part) or a
/// framework line waits for the caller, CANCELED once the page leads it; no session is not found; the filed work is
/// its artifacts, none when the caller may not read it.
/// </summary>
public sealed class A2aConversationTaskTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task Task_AnOpenTheDispatchRefused_IsSubmitted()
    {
        _rig.WaitSeconds = 0;
        _rig.Routes.OnNew = routes => routes.NeverOpens = true;

        var task = await _rig.SendMessageAsync(new { message = Message("Add a dark mode"), metadata = new { project = "alpha" } });

        State(task).Should().Be("TASK_STATE_SUBMITTED");
    }

    [Fact]
    public async Task Task_NothingAnsweredTheLastMessage_IsWorkingWithNoStatusMessage()
    {
        var routes = Open("d-1", ("user", "Add a dark mode"));
        routes.Computing = true;

        var task = await GetAsync("d-1");

        State(task).Should().Be("TASK_STATE_WORKING");
        task["status"]!["message"].Should().BeNull();
    }

    [Fact]
    public async Task Task_AReply_IsInputRequiredWithTheReplyAsText()
    {
        Open("d-1", ("user", "Add a dark mode"), ("assistant", "Which screens does it touch?"));

        var task = await GetAsync("d-1");

        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
        task["status"]!["message"]!["role"]!.GetValue<string>().Should().Be("ROLE_AGENT");
        task["status"]!["message"]!["parts"]![0]!["text"]!.GetValue<string>().Should().Be("Which screens does it touch?");
        task["id"]!.GetValue<string>().Should().Be("d-1");
        task["contextId"]!.GetValue<string>().Should().Be("d-1");
    }

    [Fact]
    public async Task Task_AQuestionTheTurnWaitsOn_IsInputRequiredWithTheQuestion()
    {
        var routes = Open("d-1", ("user", "Go"));
        routes.Computing = true;
        routes.Question = new JsonObject { ["questionId"] = "q1", ["kind"] = "freetext", ["text"] = "Which theme?" };

        var task = await GetAsync("d-1");

        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
        task["status"]!["message"]!["parts"]!.AsArray().Select(p => p!["text"]!.GetValue<string>()).Should().Equal("Which theme?");
    }

    [Fact]
    public async Task Task_AnOfferedDraft_CarriesItsProposalIdAndOpenQuestionsAsADataPart()
    {
        var routes = Open("d-1", ("user", "Write it up"), ("assistant", "Here is a spec."));
        routes.Question = new JsonObject { ["questionId"] = "p-7", ["kind"] = "approval", ["text"] = "Approve?" };
        routes.ProposalQuestions = [new JsonObject { ["question"] = "Which tracker?" }];

        var parts = (await GetAsync("d-1"))["status"]!["message"]!["parts"]!.AsArray();

        parts[0]!["text"]!.GetValue<string>().Should().Be("Here is a spec.");
        JsonNode.DeepEquals(parts[1]!["data"], JsonNode.Parse("""{"proposalId": "p-7", "openQuestions": ["Which tracker?"]}"""))
            .Should().BeTrue(parts.ToJsonString());
    }

    [Fact]
    public async Task Task_ADraftTheCallerWroteAfter_IsWorkingWhileTheTurnComputes()
    {
        var routes = Open("d-1", ("user", "Write it up"), ("assistant", "Here is a spec."), ("user", "Add the footer too"));
        routes.Question = new JsonObject { ["questionId"] = "p-7", ["kind"] = "approval", ["text"] = "Approve?" };
        routes.Computing = true;

        State(await GetAsync("d-1")).Should().Be("TASK_STATE_WORKING", "the draft was offered before the caller's last message");
    }

    [Fact]
    public async Task Task_AFrameworkLine_IsInputRequiredEvenWhileATurnComputesElsewhere()
    {
        var routes = Open("d-1", ("user", "approve"));
        routes.Notice("Filed ALPHA-12.");
        routes.Computing = true;

        State(await GetAsync("d-1")).Should().Be("TASK_STATE_INPUT_REQUIRED");
    }

    [Fact]
    public async Task Task_LedByThePage_IsCanceled()
    {
        Open("d-1", ("user", "Hi"), ("assistant", "Hello")).LedBy = "person";

        State(await GetAsync("d-1")).Should().Be("TASK_STATE_CANCELED");
    }

    [Fact]
    public async Task Task_NoSessionOnTheId_IsNotFound() =>
        (await _rig.CallAsync("GetTask", new { id = "d-unknown" }))["error"]!["code"]!.GetValue<int>().Should().Be(-32001);

    [Fact]
    public async Task Task_FiledWork_IsOneArtifactPerTicket()
    {
        Open("d-1", ("user", "approve"), ("assistant", "Filed."));
        _rig.Routes.Filed.Add(new JsonObject { ["reference"] = "https://tracker.example.test/ALPHA-12", ["title"] = "Dark mode" });

        var artifact = (await GetAsync("d-1"))["artifacts"]!.AsArray().Single()!;

        artifact["name"]!.GetValue<string>().Should().Be("https://tracker.example.test/ALPHA-12");
        artifact["parts"]![0]!["data"]!["title"]!.GetValue<string>().Should().Be("Dark mode");
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)] // the project scope answers an empty 404
    public async Task Task_FiledWorkRefused_CarriesNoArtifacts(HttpStatusCode status)
    {
        Open("d-1", ("user", "approve"), ("assistant", "Filed."));
        _rig.Routes.FiledWorkStatus = status;

        var task = await GetAsync("d-1");

        task.ContainsKey("artifacts").Should().BeFalse("a caller without runs.read is not shown the filed work");
        State(task).Should().Be("TASK_STATE_INPUT_REQUIRED");
    }

    private Tests.Server.Mcp.Talk.FakeDialogRoutes Open(string id, params (string Role, string Text)[] turns)
    {
        var routes = _rig.Routes[id].Routes;
        routes.Open = true;
        routes.Transcript.AddRange(turns);
        return routes;
    }

    private async Task<JsonObject> GetAsync(string id) =>
        (await _rig.CallAsync("GetTask", new { id }))["result"]!.AsObject();

    private static object Message(string text) =>
        new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text } } };

    private static string State(JsonObject task) => task["status"]!["state"]!.GetValue<string>();
}
