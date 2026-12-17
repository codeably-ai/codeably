using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Exceptions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Providers.Argo;

/// <summary>
/// 2026-12-17-3524b: an open Argo CD stream (grpc-gateway, newline-delimited JSON) read line by line — each line carrying
/// 'result' is one event, a blank line is skipped, a line carrying 'error' ends it. A body that breaks while being read is
/// a transient <see cref="ArgoCdException"/>. Logs name url and path only — never a header, the token or a line.
/// </summary>
public sealed class ArgoCdStream(HttpResponseMessage response, string server, string path, ILogger logger) : IDisposable
{
    public async IAsyncEnumerable<JsonNode> ResultsAsync([EnumeratorCancellation] CancellationToken ct)
    {
        using var reader = new StreamReader(await BodyAsync(ct));
        while (await LineAsync(reader, ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var node = Parse(line);
            if (node?["error"] is not null)
            {
                logger.LogInformation("Argo CD {Server} ended the stream {Path} with an error line", server, path);
                yield break;
            }
            if (node?["result"] is { } result) yield return result;
        }
    }

    public void Dispose() => response.Dispose();

    private async Task<Stream> BodyAsync(CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadAsStreamAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw Broken(ex);
        }
    }

    private async Task<string?> LineAsync(StreamReader reader, CancellationToken ct)
    {
        try
        {
            return await reader.ReadLineAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw Broken(ex);
        }
    }

    private JsonNode? Parse(string line)
    {
        try
        {
            return JsonNode.Parse(line);
        }
        catch (System.Text.Json.JsonException ex)
        {
            logger.LogWarning(ex, "Argo CD {Server} sent a line that is no JSON on the stream {Path}", server, path);
            throw new ArgoCdException($"Argo CD {server} sent a line that is no JSON on the stream {path}");
        }
    }

    private ArgoCdException Broken(Exception ex)
    {
        logger.LogInformation(ex, "Argo CD {Server} broke off the stream {Path}", server, path);
        return new ArgoCdException($"Argo CD {server} broke off the stream {path} ({ex.GetType().Name})", isTransient: true);
    }
}
