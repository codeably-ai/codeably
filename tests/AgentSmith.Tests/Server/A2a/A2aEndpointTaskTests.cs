using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aEndpointTests;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: GetTask honours historyLength; ListTasks lists only the open conversations an agent leads, newest
/// first, filtered and paged by a cursor that holds under a moving row; CancelTask deletes the conversation by its
/// session id and answers CANCELED, and refuses while a turn runs or for a caller who does not own it.
/// </summary>
public sealed class A2aEndpointTaskTests
{
    private static readonly DateTimeOffset Ten = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly A2aRig _rig = new();

    [Fact]
    public async Task GetTask_HistoryLength_KeepsTheLatestTurnsAndZeroNone()
    {
        Conversation("d-1", "agent", Ten);

        var two = (await _rig.CallAsync("GetTask", new { id = "d-1", historyLength = 2 }))["result"]!["history"]!.AsArray();
        var none = (await _rig.CallAsync("GetTask", new { id = "d-1", historyLength = 0 }))["result"]!.AsObject();

        two.Select(m => (m!["role"]!.GetValue<string>(), m["parts"]![0]!["text"]!.GetValue<string>()))
            .Should().Equal(("ROLE_USER", "Add a dark mode"), ("ROLE_AGENT", "Which screens?"));
        none.ContainsKey("history").Should().BeFalse();
    }

    [Fact]
    public async Task ListTasks_ListsOnlyOpenAgentLedConversations_NewestFirst()
    {
        Seed();

        var list = await ListAsync(new { });

        Ids(list).Should().Equal("d-b", "d-a");
        list["totalSize"]!.GetValue<int>().Should().Be(2);
        list["pageSize"]!.GetValue<int>().Should().Be(50);
        list["nextPageToken"]!.GetValue<string>().Should().BeEmpty();
        list["tasks"]!.AsArray().Should().OnlyContain(t => !t!.AsObject().ContainsKey("artifacts"));
        _rig.Routes.Requests.Should().Contain("GET /api/spec-dialog/conversations?limit=200");
    }

    [Fact]
    public async Task ListTasks_Filters_ByContextStatusAndTimestamp()
    {
        Seed();
        _rig.Routes["d-a"].Routes.Transcript.Add(("user", "And the footer?"));
        _rig.Routes["d-a"].Routes.Computing = true;

        Ids(await ListAsync(new { contextId = "d-a" })).Should().Equal("d-a");
        Ids(await ListAsync(new { status = "TASK_STATE_WORKING" })).Should().Equal("d-a");
        var after = await ListAsync(new { statusTimestampAfter = "2026-12-15T10:30:00Z" });
        Ids(after).Should().Equal("d-b");
        after["totalSize"]!.GetValue<int>().Should().Be(1);
        Code(await _rig.CallAsync("ListTasks", new { pageSize = 150 })).Should().Be(-32602);
    }

    [Fact]
    public async Task ListTasks_StatusTimestampAfter_KeepsATaskUpdatedAtThatMoment()
    {
        Seed();

        Ids(await ListAsync(new { statusTimestampAfter = "2026-12-15T11:00:00Z" })).Should().Equal("d-b");
    }

    [Fact]
    public async Task ListTasks_TheUnspecifiedStatus_FiltersNothing()
    {
        Seed();

        Ids(await ListAsync(new { status = "TASK_STATE_UNSPECIFIED" })).Should().Equal("d-b", "d-a");
    }

    [Theory]
    [InlineData("9223372036854775807|s-d-a")] // ticks past the last moment a timestamp holds
    [InlineData("not a cursor")]
    public async Task ListTasks_APageTokenItDidNotGive_IsInvalidParams(string cursor)
    {
        Seed();
        var token = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(cursor));

        Code(await _rig.CallAsync("ListTasks", new { pageToken = token })).Should().Be(-32602);
    }

    [Fact]
    public async Task ListTasks_Pages_WithACursorStableUnderAMovingRow()
    {
        Seed();

        var first = await ListAsync(new { pageSize = 1 });
        _rig.Routes["d-b"].At = Ten.AddHours(5); // the served row moves while the caller pages
        var second = await ListAsync(new { pageSize = 1, pageToken = first["nextPageToken"]!.GetValue<string>() });

        Ids(first).Should().Equal("d-b");
        Ids(second).Should().Equal("d-a");
        second["nextPageToken"]!.GetValue<string>().Should().BeEmpty();
    }

    [Fact]
    public async Task ListTasks_IncludeArtifacts_CarriesThem()
    {
        Seed();

        (await ListAsync(new { includeArtifacts = true }))["tasks"]!.AsArray()
            .Should().OnlyContain(t => t!.AsObject().ContainsKey("artifacts"));
    }

    [Fact]
    public async Task CancelTask_DeletesTheConversationAndAnswersCanceled_ThenGetTaskIsNotFound()
    {
        Conversation("d-1", "agent", Ten);

        var task = (await _rig.CallAsync("CancelTask", new { id = "d-1" }))["result"]!;

        task["status"]!["state"]!.GetValue<string>().Should().Be("TASK_STATE_CANCELED");
        _rig.Routes.Requests.Should().Contain("DELETE /api/spec-dialog/conversations/s-d-1");
        Code(await _rig.CallAsync("GetTask", new { id = "d-1" })).Should().Be(-32001);
    }

    [Fact]
    public async Task CancelTask_WhileATurnRuns_IsNotCancelable()
    {
        Conversation("d-1", "agent", Ten);
        _rig.Routes.DeleteStatus = HttpStatusCode.Conflict;

        var error = (await _rig.CallAsync("CancelTask", new { id = "d-1" }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32002);
        error["message"]!.GetValue<string>().Should().Contain("a turn runs");
    }

    [Fact]
    public async Task CancelTask_ForACallerWhoDoesNotOwnIt_IsNotCancelable()
    {
        Conversation("d-1", "agent", Ten);
        _rig.Routes.DeleteRemoves = false;

        var error = (await _rig.CallAsync("CancelTask", new { id = "d-1" }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32002);
        error["message"]!.GetValue<string>().Should().Contain("only its owner");
    }

    [Theory]
    [InlineData("person")]
    [InlineData(null)]
    public async Task CancelTask_AConversationNoAgentLeads_IsNotCancelableAndNotDeleted(string? ledBy)
    {
        Conversation("d-1", ledBy, Ten);

        var error = (await _rig.CallAsync("CancelTask", new { id = "d-1" }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32002);
        error["message"]!.GetValue<string>().Should().Contain("only a conversation an agent leads can be canceled");
        _rig.Routes.Requests.Should().NotContain(r => r.StartsWith("DELETE", StringComparison.Ordinal));
        _rig.Routes["d-1"].Routes.Open.Should().BeTrue();
    }

    private void Seed()
    {
        Conversation("d-a", "agent", Ten);
        Conversation("d-b", "agent", Ten.AddHours(1));
        Conversation("d-c", "person", Ten.AddHours(2));
        Conversation("d-d", null, Ten.AddHours(3));
        Conversation("d-e", "agent", Ten.AddHours(4)).Open = false;
    }

    private Tests.Server.Mcp.Talk.FakeDialogRoutes Conversation(string id, string? ledBy, DateTimeOffset at)
    {
        var conversation = _rig.Routes[id];
        conversation.At = at;
        conversation.Routes.Open = true;
        conversation.Routes.LedBy = ledBy;
        conversation.Routes.Transcript.AddRange([("user", "Hi"), ("assistant", "Hello"), ("user", "Add a dark mode"), ("assistant", "Which screens?")]);
        return conversation.Routes;
    }

    private async Task<JsonObject> ListAsync(object parameters) =>
        (await _rig.CallAsync("ListTasks", parameters))["result"]!.AsObject();

    private static IEnumerable<string> Ids(JsonObject list) =>
        list["tasks"]!.AsArray().Select(t => t!["id"]!.GetValue<string>());
}
