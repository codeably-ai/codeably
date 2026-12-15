using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: a JSON-RPC error object — code, message and the optional data array of typed details.</summary>
internal sealed record A2aRpcError(int Code, string Message, JsonArray? Data = null)
{
    public JsonObject ToJson()
    {
        var error = new JsonObject { ["code"] = Code, ["message"] = Message };
        if (Data is not null) error["data"] = Data.DeepClone();
        return error;
    }
}

/// <summary>2026-12-15-4d80a: a method's refusal, answered as the call's JSON-RPC error.</summary>
internal sealed class A2aRpcException(A2aRpcError error) : Exception(error.Message)
{
    public A2aRpcError Error { get; } = error;
}
