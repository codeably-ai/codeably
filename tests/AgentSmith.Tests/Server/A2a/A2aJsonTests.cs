using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Server.A2a;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the protocol records serialize as A2A 1.0's own examples (specification §6.1, §6.2, §6.3, §6.5):
/// camelCase fields, enums as proto names, a Part as its flattened oneof, unset fields left out.
/// </summary>
public sealed class A2aJsonTests
{
    [Fact]
    public void Task_WithAnArtifact_SerializesAsTheBasicExecutionExample() => Same(
        new A2aTaskPayload(new A2aTask("task-uuid", "context-uuid", new A2aTaskStatus("TASK_STATE_COMPLETED"),
            [new A2aArtifact("artifact-uuid", [A2aPart.OfText("Today will be sunny with a high of 75°F")], "Weather Report")])),
        """
        {"task": {"id": "task-uuid", "contextId": "context-uuid", "status": {"state": "TASK_STATE_COMPLETED"},
          "artifacts": [{"artifactId": "artifact-uuid", "name": "Weather Report",
            "parts": [{"text": "Today will be sunny with a high of 75°F"}]}]}}
        """);

    [Fact]
    public void Message_InAnInputRequiredStatus_SerializesAsTheMultiTurnExample() => Same(
        new A2aTaskStatus(A2aTaskStates.InputRequired, new A2aMessage("m", A2aTaskStates.RoleAgent,
            [A2aPart.OfText("I need more details. Where would you like to fly from and to?")])),
        """
        {"state": "TASK_STATE_INPUT_REQUIRED", "message": {"messageId": "m", "role": "ROLE_AGENT",
          "parts": [{"text": "I need more details. Where would you like to fly from and to?"}]}}
        """);

    [Fact]
    public void StreamResponse_ItsTaskForm_IsTheSendMessageResponsesShape() => Same(
        new A2aTaskPayload(new A2aTask("task-uuid", "task-uuid", new A2aTaskStatus(A2aTaskStates.Working))),
        """{"task": {"id": "task-uuid", "contextId": "task-uuid", "status": {"state": "TASK_STATE_WORKING"}}}""");

    [Fact]
    public void Part_Data_IsTheFlattenedOneofWithItsMediaType() => Same(
        new A2aPart(Data: JsonNode.Parse("""{"proposalId": "p-7"}"""), MediaType: "application/json"),
        """{"data": {"proposalId": "p-7"}, "mediaType": "application/json"}""");

    [Fact]
    public void ListTasksResponse_SerializesAsTheListingExample() => Same(
        new A2aTaskList([new A2aTask("3f36", "c295", new A2aTaskStatus("TASK_STATE_COMPLETED", Timestamp:
            A2aJson.Timestamp(new DateTimeOffset(2024, 3, 15, 10, 15, 0, TimeSpan.Zero))))], "", 10, 5),
        """
        {"tasks": [{"id": "3f36", "contextId": "c295",
          "status": {"state": "TASK_STATE_COMPLETED", "timestamp": "2024-03-15T10:15:00.000Z"}}],
         "nextPageToken": "", "pageSize": 10, "totalSize": 5}
        """);

    private static void Same(object value, string expected) =>
        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(value, value.GetType(), A2aJson.Options), JsonNode.Parse(expected))
            .Should().BeTrue(JsonSerializer.Serialize(value, value.GetType(), A2aJson.Options));
}
