using System.Net;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aEndpointTests;
using static AgentSmith.Tests.Server.A2a.A2aRig;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: the four push configuration methods and the inline config of a send — -32003 while push is off or no
/// master key seals credentials; an http, private or loopback url and a config past the cap are refused before anything
/// is stored or sent; an inline config is stored on the session the send opened; answers never carry the credentials or
/// the token; a task the caller cannot read is -32001.
/// </summary>
public sealed class A2aPushConfigsTests
{
    private const string Hook = "https://93.184.216.34/hook";
    private readonly A2aRig _rig = new() { PushEnabled = true };

    [Theory]
    [InlineData("CreateTaskPushNotificationConfig")]
    [InlineData("GetTaskPushNotificationConfig")]
    [InlineData("ListTaskPushNotificationConfigs")]
    [InlineData("DeleteTaskPushNotificationConfig")]
    public async Task Methods_PushOffOrNoMasterKey_Answer32003(string method)
    {
        _rig.Opened("d-1");
        _rig.PushEnabled = false;
        var off = (await _rig.CallAsync(method, Config("d-1", Hook)))["error"]!;
        (_rig.PushEnabled, _rig.Push.Targets.Unavailable) = (true, "No master key is configured");
        var keyless = (await _rig.CallAsync(method, Config("d-1", Hook)))["error"]!;

        off["code"]!.GetValue<int>().Should().Be(-32003);
        off["message"]!.GetValue<string>().Should().Contain("dialogue.a2a_push_enabled");
        keyless["code"]!.GetValue<int>().Should().Be(-32003);
        keyless["message"]!.GetValue<string>().Should().Contain("master key");
    }

    [Theory]
    [InlineData("http://93.184.216.34/hook", "not an https address")]
    [InlineData("https://10.1.2.3/hook", "not a public address")]
    [InlineData("https://127.0.0.1/hook", "not a public address")]
    public async Task Create_AnHttpPrivateOrLoopbackUrl_IsRefused(string url, string says)
    {
        _rig.Opened("d-1");

        var error = (await _rig.CallAsync("CreateTaskPushNotificationConfig", Config("d-1", url)))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error["message"]!.GetValue<string>().Should().Contain("push notification url is refused").And.Contain(says);
        _rig.Push.Targets.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_PastTheCap_IsRefusedNamingTheValueAndTheKey()
    {
        _rig.Opened("d-1");
        _rig.PushCap = 1;
        await _rig.CallAsync("CreateTaskPushNotificationConfig", Config("d-1", Hook));

        var error = (await _rig.CallAsync("CreateTaskPushNotificationConfig", Config("d-1", Hook)))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32602);
        error["message"]!.GetValue<string>().Should().Contain("dialogue.a2a_push_configs_per_task = 1");
        _rig.Push.Targets.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Send_AnInlineRefusal_SendsNoMessage()
    {
        var conversation = _rig.Opened("d-1");

        var error = await _rig.CallAsync("SendMessage", new
        {
            message = new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text = "Go on" } }, taskId = "d-1" },
            configuration = new { taskPushNotificationConfig = new { url = "https://127.0.0.1/hook" } },
        });

        Code(error).Should().Be(-32602);
        conversation.Posts.Should().BeEmpty("a refusal never follows an accepted message");
    }

    [Fact]
    public async Task Send_AnInlineConfigOnAnOpeningSend_IsStoredWithTheOpenedSession()
    {
        _rig.Routes.OnNew = routes => routes.OnPost = (r, _) => r.Transcript.Add(("assistant", "Which screens?"));

        var task = await _rig.SendMessageAsync(new
        {
            message = Message("Add a dark mode"), metadata = new { project = "alpha" },
            configuration = new { taskPushNotificationConfig = new { url = Hook, authentication = new { scheme = "Bearer", credentials = "c-1" } } },
        });
        await _rig.Push.Dispatched.SettleAsync();

        var (stored, setBy) = _rig.Push.Targets.Stored.Single();
        stored.DialogId.Should().Be(task["id"]!.GetValue<string>());
        stored.SessionId.Should().Be(_rig.Routes.Conversations.Values.Single().SessionId);
        (stored.Url, stored.Scheme, stored.Credentials!.Reveal()).Should().Be((Hook, "Bearer", "c-1"));
        setBy.Should().Be("an A2A client", "the caller has no display name here");
    }

    [Fact]
    public async Task Answers_NeverCarryTheCredentialsOrTheToken()
    {
        _rig.Opened("d-1");

        var created = await _rig.CallAsync("CreateTaskPushNotificationConfig",
            new { taskId = "d-1", id = "p-1", url = Hook, token = "tok-secret-1", authentication = new { scheme = "Bearer", credentials = "cred-secret-1" } });
        var read = await _rig.CallAsync("GetTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" });
        var listed = await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1" });

        foreach (var answer in new[] { created, read, listed })
            answer.ToJsonString().Should().NotContain("tok-secret-1").And.NotContain("cred-secret-1").And.NotContain("credentials");
        JsonNode.DeepEquals(read["result"], JsonNode.Parse($$$"""{"id": "p-1", "taskId": "d-1", "url": "{{{Hook}}}", "authentication": {"scheme": "Bearer"}}"""))
            .Should().BeTrue();
        listed["result"]!["configs"]!.AsArray().Should().ContainSingle();
        listed["result"]!["nextPageToken"]!.GetValue<string>().Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_RemovesIt_AndAnswersAnEmptyObject()
    {
        _rig.Opened("d-1");
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = Hook });

        var deleted = await _rig.CallAsync("DeleteTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" });

        deleted["result"]!.AsObject().Count.Should().Be(0);
        Code(await _rig.CallAsync("GetTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" })).Should().Be(-32001);
        (await _rig.CallAsync("DeleteTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1" }))["result"]!.AsObject().Count
            .Should().Be(0, "a delete of a webhook that is gone already is answered as done");
    }

    [Fact]
    public async Task List_PagesByTheLastConfigServed()
    {
        _rig.Opened("d-1");
        foreach (var id in new[] { "p-1", "p-2", "p-3" })
            await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id, url = Hook });

        var first = (await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1", pageSize = 2 }))["result"]!;
        var token = first["nextPageToken"]!.GetValue<string>();
        var second = (await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1", pageSize = 2, pageToken = token }))["result"]!;

        first["configs"]!.AsArray().Select(c => c!["id"]!.GetValue<string>()).Should().Equal("p-1", "p-2");
        second["configs"]!.AsArray().Select(c => c!["id"]!.GetValue<string>()).Should().Equal("p-3");
        second["nextPageToken"]!.GetValue<string>().Should().BeEmpty();
    }

    [Fact]
    public async Task Methods_ATaskTheCallerCannotRead_Answer32001()
    {
        _rig.Opened("d-1").ReadStatus = HttpStatusCode.Forbidden;

        Code(await _rig.CallAsync("CreateTaskPushNotificationConfig", Config("d-1", Hook))).Should().Be(-32001);
        Code(await _rig.CallAsync("CreateTaskPushNotificationConfig", Config("d-404", Hook))).Should().Be(-32001);
        Code(await _rig.CallAsync("ListTaskPushNotificationConfigs", new { taskId = "d-1" })).Should().Be(-32001);
        _rig.Push.Targets.Stored.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(false, null, false)]
    [InlineData(true, "No master key is configured", false)]
    public void Offered_NeedsTheSwitchAndAMasterKey(bool enabled, string? unavailable, bool offered)
    {
        _rig.Push.Targets.Unavailable = unavailable;

        _rig.Push.Policy().Offered(new DialogueGlobalConfig { A2aPushEnabled = enabled }).Should().Be(offered);
    }

    private static object Config(string taskId, string url) => new { taskId, id = "p-1", url };
}
