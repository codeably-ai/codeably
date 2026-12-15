using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Features;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: a stream's answer, written by hand on the response body as text/event-stream (A2A 1.0 §9.4.2): each
/// event one data: line holding a JSON-RPC response with the request's id, flushed at once; a keepalive is an SSE
/// comment. Cache-Control: no-cache, no-transform keeps the dashboard's rewrite proxy from compressing (and so holding
/// back) the stream, X-Accel-Buffering: no an ingress from buffering it. The request's abort, or a write on a dead
/// connection (an IOException, ConnectionResetException among them), ends it quietly: that is no error.
/// </summary>
internal sealed class A2aEventStreamResult(JsonNode? id, A2aEventStream stream, ILogger logger) : IResult
{
    internal const string ContentType = "text/event-stream";
    internal const string CacheControl = "no-cache, no-transform";
    internal const string AccelBuffering = "X-Accel-Buffering";

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        var response = httpContext.Response;
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = ContentType;
        response.Headers.CacheControl = CacheControl;
        response.Headers[AccelBuffering] = "no";
        httpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        await WriteAllAsync(response, httpContext.RequestAborted);
    }

    /// <summary>One event as it goes on the wire: a data: line and the blank line that ends it, or a comment.</summary>
    public static string Frame(JsonNode? id, A2aStreamEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.IsKeepalive) return ": keepalive\n\n";
        var envelope = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone() };
        if (item.Error is { } error) envelope["error"] = error.ToJson();
        else envelope["result"] = JsonSerializer.SerializeToNode(item.Result, item.Result!.GetType(), A2aJson.Options);
        return $"data: {envelope.ToJsonString()}\n\n";
    }

    private async Task WriteAllAsync(HttpResponse response, CancellationToken ct)
    {
        try
        {
            await WriteAsync(response, A2aStreamEvent.Of(stream.First), ct);
            await foreach (var item in stream.Rest.WithCancellation(ct)) await WriteAsync(response, item, ct);
        }
        catch (Exception gone) when (Gone(gone, ct))
        {
            // The client went away (an abort, or a write on a dead connection); nothing is left to tell it.
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "An A2A stream failed");
            await FailAsync(response, ct);
        }
    }

    // The error event is the stream's last word; a connection that died meanwhile takes it with it.
    private async Task FailAsync(HttpResponse response, CancellationToken ct)
    {
        try
        {
            await WriteAsync(response, new A2aStreamEvent(null, new A2aRpcError(A2aErrors.Internal, "Internal error")), ct);
        }
        catch (Exception gone) when (gone is IOException or OperationCanceledException)
        {
            // Nobody reads it any more.
        }
    }

    private static bool Gone(Exception failed, CancellationToken ct) =>
        failed is IOException || (failed is OperationCanceledException && ct.IsCancellationRequested);

    private async Task WriteAsync(HttpResponse response, A2aStreamEvent item, CancellationToken ct)
    {
        await response.Body.WriteAsync(Encoding.UTF8.GetBytes(Frame(id, item)), ct);
        await response.Body.FlushAsync(ct);
    }
}
