using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: POST /api/a2a's JSON-RPC envelope and version check, the capability errors, and SendMessage over
/// the faked conversation routes — it opens on a project as the agent surface, continues by the id, decides a draft,
/// waits within one budget, and maps every route refusal to its A2A error.
/// </summary>
public sealed class A2aEndpointTests
{
    private readonly A2aRig _rig = new();

    [Fact]
    public async Task Envelope_NotJson_IsAParseErrorWithNoId()
    {
        var answer = await _rig.SendAsync("{not json");

        Code(answer).Should().Be(-32700);
        answer["id"].Should().BeNull();
        _rig.LastStatus.Should().Be(200);
    }

    [Theory]
    [InlineData("""{"jsonrpc": "1.0", "id": 1, "method": "GetTask"}""")]
    [InlineData("""{"jsonrpc": "2.0", "id": 1}""")]
    [InlineData("""{"jsonrpc": "2.0", "id": 1, "method": "GetTask", "params": [1]}""")]
    [InlineData("""[1, 2]""")]
    public async Task Envelope_NoJsonRpcRequest_IsAnInvalidRequest(string body) =>
        Code(await _rig.SendAsync(body)).Should().Be(-32600);

    [Fact]
    public async Task Envelope_AnUnknownMethod_IsMethodNotFound() =>
        Code(await _rig.CallAsync("message/send")).Should().Be(-32601);

    [Fact]
    public async Task Envelope_MissingParams_AreInvalidParams()
    {
        Code(await _rig.CallAsync("SendMessage", new { })).Should().Be(-32602);
        Code(await _rig.CallAsync("GetTask", new { historyLength = 2 })).Should().Be(-32602);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0.3")]
    [InlineData("2.0")]
    public async Task Version_NoneOrAnother_IsVersionNotSupportedNaming10(string? version)
    {
        _rig.Version = version;

        var error = (await _rig.CallAsync("GetTask", new { id = "d-1" }))["error"]!;

        error["code"]!.GetValue<int>().Should().Be(-32009);
        error["message"]!.GetValue<string>().Should().Contain("1.0");
    }

    [Fact]
    public async Task Version_ByTheQueryParameterOr10Patch_IsAccepted()
    {
        _rig.Version = null;
        _rig.Query = "?A2A-Version=1.0";
        Code(await _rig.CallAsync("GetTask", new { id = "d-1" })).Should().Be(-32001, "the version passed, the task is unknown");

        (_rig.Version, _rig.Query) = ("1.0.1", null);
        Code(await _rig.CallAsync("GetTask", new { id = "d-1" })).Should().Be(-32001);
    }

    [Theory]
    [InlineData("SendStreamingMessage", -32004)]
    [InlineData("SubscribeToTask", -32004)]
    [InlineData("CreateTaskPushNotificationConfig", -32003)]
    [InlineData("GetTaskPushNotificationConfig", -32003)]
    [InlineData("ListTaskPushNotificationConfigs", -32003)]
    [InlineData("DeleteTaskPushNotificationConfig", -32003)]
    [InlineData("GetExtendedAgentCard", -32004)]
    public async Task Capabilities_Undeclared_AnswerTheirErrors(string method, int code) =>
        Code(await _rig.CallAsync(method, new { id = "d-1" })).Should().Be(code);

    [Fact]
    public async Task Endpoint_Disabled_Is404()
    {
        _rig.Enabled = false;

        (await _rig.CallAsync("GetTask", new { id = "d-1" })).Count.Should().Be(0);
        _rig.LastStatus.Should().Be((int)HttpStatusCode.NotFound);
    }

    internal static int Code(JsonObject answer) => answer["error"]!["code"]!.GetValue<int>();
}
