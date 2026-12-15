using System.Net;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aEndpointTests;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: a webhook belongs to whoever registered it — another caller on the same conversation neither lists,
/// reads nor deletes it, and their messages are not posted to it; Get, List and Delete need a task the caller can read,
/// and a conversation behind it; a Delete of an id that is not there is done; the task is checked readable before the cap or an id
/// says anything; a create that loses a race for its id, or a scheme without credentials, is a worded -32602. Webhooks
/// belong to one conversation: a task id with none open now holds none (-32001), and a conversation reopened on a dialog
/// id neither lists nor posts to an earlier one's. The cap counts the caller's own alone.
/// </summary>
public sealed class A2aPushOwnershipTests
{
    private const string HookA = "https://93.184.216.34/a";
    private const string HookB = "https://93.184.216.34/b";
    private readonly A2aRig _rig = new() { PushEnabled = true };

    [Fact]
    public async Task AnotherCaller_CannotListGetOrDeleteMyWebhook()
    {
        _rig.Opened("d-1");
        _rig.Subject = "ann";
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });

        _rig.Subject = "bob";
        var listed = await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1" });
        var read = await _rig.CallAsync("GetTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" });
        await _rig.CallAsync("DeleteTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" });

        listed["result"]!["configs"]!.AsArray().Should().BeEmpty();
        Code(read).Should().Be(-32001);
        _rig.Subject = "ann";
        (await _rig.CallAsync("GetTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" }))["result"]!["url"]!
            .GetValue<string>().Should().Be(HookA, "bob's delete removed nothing of ann's");
    }

    [Fact]
    public async Task MyMessage_IsNotPostedToAnotherCallersWebhook()
    {
        var routes = _rig.Opened("d-1");
        routes.OnPost = (r, _) => r.Transcript.Add(("assistant", "Which footer?"));
        _rig.Subject = "bob";
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookB });
        _rig.Subject = "ann";
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });

        await _rig.SendMessageAsync(A2aRig.Text("And the footer?", taskId: "d-1"));
        await _rig.Push.Dispatched.SettleAsync();

        _rig.Push.Webhooks.Said(HookA).Should().NotBeEmpty();
        _rig.Push.Webhooks.Said(HookB).Should().BeEmpty("bob's webhook hears of bob's messages only");
    }

    [Theory]
    [InlineData("GetTaskPushNotificationConfig")]
    [InlineData("ListTaskPushNotificationConfigs")]
    [InlineData("DeleteTaskPushNotificationConfig")]
    public async Task Methods_OnATaskWithNoConversationNow_Answer32001(string method)
    {
        var routes = _rig.Opened("d-1");
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        routes.Open = false;

        Code(await _rig.CallAsync(method, new { taskId = "d-1", id = "p-1" })).Should().Be(-32001, "the conversation was closed");
        Code(await _rig.CallAsync(method, new { taskId = "d-404", id = "p-1" })).Should().Be(-32001, "no conversation was ever there");
        _rig.Push.Targets.Stored.Should().ContainSingle("the closed conversation's webhook goes when it is deleted");
    }

    [Fact]
    public async Task AConversationReopenedOnTheDialogId_NeitherListsNorPostsToTheEarlierOnes()
    {
        var routes = _rig.Opened("d-1");
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        _rig.Routes["d-1"].SessionId = "s-d-1-reopened";
        routes.OnPost = (r, _) => r.Transcript.Add(("assistant", "Which footer?"));

        var listed = await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1" });
        await _rig.SendMessageAsync(A2aRig.Text("And the footer?", taskId: "d-1"));
        await _rig.Push.Dispatched.SettleAsync();

        listed["result"]!["configs"]!.AsArray().Should().BeEmpty();
        _rig.Push.Webhooks.Posts.Should().BeEmpty();
        (await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA }))["result"]
            .Should().NotBeNull("the id is free again in the new conversation");
    }

    [Fact]
    public async Task TheCap_CountsTheCallersOwnWebhooksAlone()
    {
        _rig.Opened("d-1");
        _rig.PushCap = 1;
        _rig.Subject = "bob";
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookB });

        _rig.Subject = "ann";
        var first = await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        var second = (await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-2", url = HookA }))["error"]!;

        first["result"].Should().NotBeNull("bob's webhook does not count against ann");
        second["code"]!.GetValue<int>().Should().Be(-32602);
        second["message"]!.GetValue<string>().Should().Contain("You hold the most").And.Contain("dialogue.a2a_push_configs_per_task = 1");
    }

    [Fact]
    public async Task Delete_AnIdNeverRegistered_AnswersAnEmptyObject()
    {
        _rig.Opened("d-1");

        var deleted = await _rig.CallAsync("DeleteTaskPushNotificationConfig", new { taskId = "d-1", id = "p-9" });

        deleted["result"]!.AsObject().Count.Should().Be(0);
    }

    [Fact]
    public async Task Delete_OnATaskTheCallerCannotRead_Answers32001()
    {
        _rig.Opened("d-1").ReadStatus = HttpStatusCode.Forbidden;

        Code(await _rig.CallAsync("DeleteTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" })).Should().Be(-32001);
    }

    [Fact]
    public async Task ASendWithAnInlineConfig_OnATaskTheCallerCannotRead_Answers32001BeforeTheCap()
    {
        _rig.Opened("d-1").ReadStatus = HttpStatusCode.Forbidden;
        _rig.PushCap = 0;

        var error = await _rig.CallAsync("SendMessage", new
        {
            message = new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text = "Go on" } }, taskId = "d-1" },
            configuration = new { taskPushNotificationConfig = new { url = HookA } },
        });

        Code(error).Should().Be(-32001, "the cap tells nothing about a task the caller cannot read");
    }

    [Fact]
    public async Task Create_OnATaskTheCallerCannotRead_Answers32001BeforeTheCap()
    {
        _rig.Opened("d-1").ReadStatus = HttpStatusCode.Forbidden;
        _rig.PushCap = 0;

        Code(await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA })).Should().Be(-32001);
    }

    [Fact]
    public async Task Create_ThatLosesARaceForItsId_IsAWordedDuplicate()
    {
        _rig.Opened("d-1");
        _rig.Push.Targets.ConflictOnAdd = true;

        var error = (await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error["message"]!.GetValue<string>().Should().Contain("already hold a push notification config p-1");
    }

    [Fact]
    public async Task Create_ASchemeWithoutCredentials_IsRefused()
    {
        _rig.Opened("d-1");

        var error = (await _rig.CallAsync("CreateTaskPushNotificationConfig",
            new { taskId = "d-1", id = "p-1", url = HookA, authentication = new { scheme = "Bearer" } }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error["message"]!.GetValue<string>().Should().Contain("authentication.credentials is required");
        _rig.Push.Targets.Stored.Should().BeEmpty();
    }
}
