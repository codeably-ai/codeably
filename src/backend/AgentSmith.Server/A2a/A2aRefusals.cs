using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a conversation route's refusal as the A2A error it means. 400 and the secret guard's 422 are the
/// caller's params (the guard's sentence, never the text); 403 and 404 are a conversation the caller cannot see; a 409
/// naming a leader is the page leading it, so the task reads CANCELED; any other 409 (the PoC chat's) is no task here.
/// </summary>
internal static class A2aRefusals
{
    public static A2aRpcException Of(TalkRouteRefusedException refused, string conversation)
    {
        ArgumentNullException.ThrowIfNull(refused);
        var answer = refused.Answer;
        var body = Body(answer.Body);
        return answer.Status switch
        {
            StatusCodes.Status400BadRequest => A2aErrors.Params(Text(body, "error") ?? Plain(answer.Body)),
            StatusCodes.Status422UnprocessableEntity =>
                A2aErrors.Params(Text(body, "error") ?? "The message holds a secret and was not sent."),
            StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound => A2aErrors.NotFound(conversation),
            StatusCodes.Status409Conflict when Text(body, "leader") is not null => A2aErrors.Unsupported(
                Text(body, "error") ?? "A person leads this conversation in the dashboard.", conversation, A2aTaskStates.Canceled),
            StatusCodes.Status409Conflict => A2aErrors.NotFound(conversation,
                $"Conversation {conversation} is not one an agent can write in: {Text(body, "error") ?? Plain(answer.Body)}"),
            _ => new A2aRpcException(new(A2aErrors.Internal, $"Internal error: a conversation route answered {answer.Status}.")),
        };
    }

    private static JsonObject? Body(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Plain(string text) => text.Trim('"', ' ');

    private static string? Text(JsonObject? body, string name) =>
        body?[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
}
