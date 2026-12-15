using System.Text;
using System.Text.Json;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: one POST of a StreamResponse to one webhook (A2A §4.3.3) — Content-Type application/a2a+json, the
/// Authorization "{scheme} {credentials}" and X-A2A-Notification-Token the client registered — over the named client that
/// dials public addresses only, through no proxy, following no redirect. One attempt, bounded by
/// dialogue.a2a_push_timeout_seconds. A failure is logged with the config's id and the status or error, never the url or
/// a secret; a webhook whose values did not open is skipped, never posted to without them.
/// </summary>
internal sealed class A2aPushPoster(IHttpClientFactory clients, ILogger<A2aPushPoster> logger)
{
    internal const string ClientName = "a2a-push";
    internal const string MediaType = "application/a2a+json";
    internal const string TokenHeader = "X-A2A-Notification-Token";
    private const int MinimumSeconds = 1; // not a limit: a timeout of 0 or less would cancel every POST before it starts

    public async Task PostAsync(string task, Services.A2a.A2aPushDelivery to, object payload, int timeoutSeconds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(payload);
        if (to.Unreadable is { } why)
        {
            logger.LogWarning("A2A push config {Config} of task {Task} was skipped: {Reason}", to.ConfigId, task, why);
            return;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var seconds = Math.Max(MinimumSeconds, timeoutSeconds);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        await SendAsync(task, to, payload, seconds, timeout.Token, ct);
    }

    private async Task SendAsync(
        string task, Services.A2a.A2aPushDelivery to, object payload, int seconds, CancellationToken bounded, CancellationToken ct)
    {
        try
        {
            using var request = Request(to, payload);
            using var answer = await clients.CreateClient(ClientName).SendAsync(request, bounded);
            if (!answer.IsSuccessStatusCode)
                logger.LogWarning("A2A push config {Config} of task {Task}: the webhook answered {Status}", to.ConfigId, task, (int)answer.StatusCode);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("A2A push config {Config} of task {Task}: no answer within {Seconds} s ({Key})",
                to.ConfigId, task, seconds, A2aPushPolicy.TimeoutKey);
        }
        catch (HttpRequestException failed)
        {
            logger.LogWarning("A2A push config {Config} of task {Task}: the webhook could not be reached ({Error})",
                to.ConfigId, task, failed.HttpRequestError);
        }
    }

    private static HttpRequestMessage Request(Services.A2a.A2aPushDelivery to, object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, to.Url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, payload.GetType(), A2aJson.Options), Encoding.UTF8, MediaType),
        };
        if (to.Authorization is { } authorization) request.Headers.TryAddWithoutValidation("Authorization", authorization.Reveal());
        if (to.Token is { } token) request.Headers.TryAddWithoutValidation(TokenHeader, token.Reveal());
        return request;
    }
}
