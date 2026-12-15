using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the JSON-RPC and A2A errors this host answers (A2A 1.0 §5.4, §9.5). An A2A error carries a
/// google.rpc.ErrorInfo detail naming its reason, and the task's id where one is concerned.
/// </summary>
internal static class A2aErrors
{
    public const int ParseError = -32700; // not a limit: an error code
    public const int InvalidRequest = -32600; // not a limit: an error code
    public const int MethodNotFound = -32601; // not a limit: an error code
    public const int InvalidParams = -32602; // not a limit: an error code
    public const int Internal = -32603; // not a limit: an error code
    public const int TaskNotFound = -32001; // not a limit: an error code
    public const int TaskNotCancelable = -32002; // not a limit: an error code
    public const int PushNotSupported = -32003; // not a limit: an error code
    public const int UnsupportedOperation = -32004; // not a limit: an error code
    public const int ContentTypeNotSupported = -32005; // not a limit: an error code
    public const int VersionNotSupported = -32009; // not a limit: an error code

    public static A2aRpcException Params(string message) => new(new(InvalidParams, message));

    public static A2aRpcException NotFound(string id, string? why = null) =>
        A2a(TaskNotFound, why ?? $"There is no open conversation {id}.", "TASK_NOT_FOUND", id);

    public static A2aRpcException NotCancelable(string id, string why) =>
        A2a(TaskNotCancelable, $"Conversation {id} cannot be canceled: {why}.", "TASK_NOT_CANCELABLE", id);

    public static A2aRpcException Unsupported(string message, string? id = null, string? state = null) =>
        A2a(UnsupportedOperation, message, "UNSUPPORTED_OPERATION", id, state);

    /// <summary>2026-12-15-4d80c: push is off here, for the reason given; the card declares pushNotifications false.</summary>
    public static A2aRpcException PushNotifications(string why) =>
        A2a(PushNotSupported, $"This agent sends no push notifications: {why}. Its card declares pushNotifications false; "
            + "read the task with GetTask or follow it with SubscribeToTask.", "PUSH_NOTIFICATION_NOT_SUPPORTED");

    public static A2aRpcException ContentType(string kind) =>
        A2a(ContentTypeNotSupported, $"A {kind} part is not taken; send text parts, or a data part "
            + "{\"decide\": {\"proposalId\", \"decision\": \"approve\" or \"reject\"}}.", "CONTENT_TYPE_NOT_SUPPORTED");

    public static A2aRpcException Version(string? asked) =>
        A2a(VersionNotSupported, $"A2A version {(string.IsNullOrEmpty(asked) ? "0.3 (none sent)" : asked)} is not "
            + "supported; this agent speaks 1.0. Send the header A2A-Version: 1.0.", "VERSION_NOT_SUPPORTED");

    private static A2aRpcException A2a(int code, string message, string reason, string? id = null, string? state = null)
    {
        var metadata = new JsonObject();
        if (id is not null) metadata["taskId"] = id;
        if (state is not null) metadata["state"] = state;
        return new(new(code, message, [new JsonObject
        {
            ["@type"] = "type.googleapis.com/google.rpc.ErrorInfo", ["reason"] = reason,
            ["domain"] = "a2a-protocol.org", ["metadata"] = metadata,
        }]));
    }
}
