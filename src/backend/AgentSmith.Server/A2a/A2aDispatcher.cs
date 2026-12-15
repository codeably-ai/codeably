using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Net.Http.Headers;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: POST /api/a2a — one JSON-RPC 2.0 request in, its result or error out (always HTTP 200, as the
/// binding has it). The body is read, the version checked (1.0 only), the method found and called with the caller's
/// Authorization and a wait budget starting now. dialogue.a2a_enabled off answers 404. 2026-12-15-4d80b: a streaming
/// method answers text/event-stream once it has opened (<see cref="A2aEventStreamResult"/>); a refusal before is the
/// plain JSON-RPC error.
/// </summary>
internal sealed class A2aDispatcher(
    IEnumerable<IA2aMethod> methods, IEnumerable<IA2aStreamingMethod> streams, ILogger<A2aDispatcher> logger)
{
    public async Task<IResult> HandleAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        var dialogue = http.RequestServices.GetService<DialogueGlobalConfig>() ?? new DialogueGlobalConfig();
        if (!dialogue.A2aEnabled) return Results.NotFound();
        var budget = A2aBudget.StartingNow(dialogue.A2aWaitSeconds);
        using var reader = new StreamReader(http.Request.Body);
        var body = await reader.ReadToEndAsync(http.RequestAborted);
        return await AnswerAsync(http, body, budget, dialogue);
    }

    private async Task<IResult> AnswerAsync(HttpContext http, string body, A2aBudget budget, DialogueGlobalConfig dialogue)
    {
        A2aRpcRequest request;
        try
        {
            request = A2aRpcRequest.Read(body);
        }
        catch (A2aRpcRequestException bad)
        {
            return Respond(bad.Id, "error", bad.Error.ToJson());
        }
        return await RespondAsync(http, request, budget, dialogue);
    }

    private async Task<IResult> RespondAsync(HttpContext http, A2aRpcRequest request, A2aBudget budget, DialogueGlobalConfig dialogue)
    {
        try
        {
            A2aVersion.Check(http.Request);
            var call = new A2aCall(request.Params, http.Request.Headers[HeaderNames.Authorization].ToString(), budget, dialogue,
                Security.DisplayName.Of(http.User), Services.SpecDialog.SpecDialogOwnership.PrincipalOf(http.User));
            if (streams.FirstOrDefault(s => s.Name == request.Method) is { } streaming)
                return new A2aEventStreamResult(request.Id, await streaming.OpenAsync(call, http.RequestAborted), logger);
            var result = await MethodOf(request.Method).InvokeAsync(call, http.RequestAborted);
            return Respond(request.Id, "result", JsonSerializer.SerializeToNode(result, result.GetType(), A2aJson.Options));
        }
        catch (A2aRpcException refused)
        {
            return Respond(request.Id, "error", refused.Error.ToJson());
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "An A2A call failed");
            return Respond(request.Id, "error", new A2aRpcError(A2aErrors.Internal, "Internal error").ToJson());
        }
    }

    private IA2aMethod MethodOf(string name) =>
        methods.FirstOrDefault(m => m.Name == name)
            ?? throw A2aUnsupportedMethods.Of(name)
            ?? new A2aRpcException(new(A2aErrors.MethodNotFound, $"Method not found: {name}"));

    private static IResult Respond(JsonNode? id, string member, JsonNode? payload) => Results.Content(
        new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), [member] = payload }.ToJsonString(),
        "application/json");
}
