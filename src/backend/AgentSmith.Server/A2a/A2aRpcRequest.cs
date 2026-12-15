using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: one JSON-RPC 2.0 request as read — its id (string, number or none), method and params.</summary>
internal sealed record A2aRpcRequest(JsonNode? Id, string Method, JsonObject Params)
{
    /// <summary>The request in <paramref name="body"/>; a body that is no JSON throws -32700, one that is no JSON-RPC 2.0
    /// request -32600, carrying whatever id could be read.</summary>
    public static A2aRpcRequest Read(string body)
    {
        if (Parse(body) is not JsonObject request) throw Invalid(null, "The request is not a JSON object.");
        var id = IdOf(request);
        if (!IsString(request["jsonrpc"], out var version) || version != "2.0") throw Invalid(id, "jsonrpc must be \"2.0\".");
        if (!IsString(request["method"], out var method)) throw Invalid(id, "method is a string.");
        return new A2aRpcRequest(id, method, ParamsOf(request, id));
    }

    private static JsonNode? Parse(string body)
    {
        try
        {
            return JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            throw new A2aRpcRequestException(null, new(A2aErrors.ParseError, "Invalid JSON payload"));
        }
    }

    private static JsonNode? IdOf(JsonObject request) => request["id"] switch
    {
        null => null,
        JsonValue value when value.GetValueKind() is JsonValueKind.String or JsonValueKind.Number => value.DeepClone(),
        _ => throw Invalid(null, "id is a string or a number."),
    };

    private static JsonObject ParamsOf(JsonObject request, JsonNode? id) => request["params"] switch
    {
        null => [],
        JsonObject given => (JsonObject)given.DeepClone(),
        _ => throw Invalid(id, "params is an object."),
    };

    private static bool IsString(JsonNode? node, out string text)
    {
        var found = node is JsonValue value && value.GetValueKind() == JsonValueKind.String;
        text = found ? node!.GetValue<string>() : string.Empty;
        return found;
    }

    private static A2aRpcRequestException Invalid(JsonNode? id, string why) =>
        new(id, new(A2aErrors.InvalidRequest, $"Request payload validation error: {why}"));
}

/// <summary>2026-12-15-4d80a: a body that is no JSON-RPC request, with the id it carried if any.</summary>
internal sealed class A2aRpcRequestException(JsonNode? id, A2aRpcError error) : Exception(error.Message)
{
    public JsonNode? Id { get; } = id;

    public A2aRpcError Error { get; } = error;
}
