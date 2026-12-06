namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: a route talk called answered other than 2xx; the message is the route's status and text.</summary>
internal sealed class TalkRouteRefusedException(McpRouteAnswer answer)
    : Exception($"The route answered {answer.Status}{(answer.Body.Length == 0 ? "." : $": {answer.Body}")}");
