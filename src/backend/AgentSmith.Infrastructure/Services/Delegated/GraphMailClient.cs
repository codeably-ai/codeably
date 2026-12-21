using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-20-7534d: GET against Microsoft Graph v1.0 under one mailbox — <c>/users/{mailbox}</c>, or <c>/me</c> for the
/// person's own — with the person's access token and a text body preferred. A missing resource answers null; any other
/// refusal or an outage is a <see cref="DataSourceException"/> naming the status and Graph's error code, never the token.
/// </summary>
public sealed class GraphMailClient(HttpClient http, ILogger<GraphMailClient> logger)
{
    public const string Root = "https://graph.microsoft.com/v1.0";

    /// <summary>The JSON Graph answered for <paramref name="pathAndQuery"/> under the mailbox; null when it is not there.</summary>
    public async Task<JsonElement?> GetAsync(string? mailbox, string pathAndQuery, DataSourceCall call, string connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var token = call.AccessToken ?? throw new DataSourceException($"Connection '{connection}' was read without the person's access token.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(call.TimeoutSeconds));
        try
        {
            using var answer = await http.SendAsync(Request(mailbox, pathAndQuery, token), timeout.Token);
            var text = await answer.Content.ReadAsStringAsync(timeout.Token);
            if (answer.StatusCode == HttpStatusCode.NotFound) return null;
            if (!answer.IsSuccessStatusCode) throw Refused(connection, answer.StatusCode, text);
            using var body = JsonDocument.Parse(text);
            return body.RootElement.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Graph did not answer for connection {Connection}", connection);
            throw new DataSourceException($"Connection '{connection}' did not answer: {(ex is OperationCanceledException ? "Graph ran past data_layer.query_timeout_seconds or the read was cancelled" : "Graph could not be reached")}.", ex);
        }
    }

    /// <summary>The path of a mailbox: the person's own (<c>/me</c>) or the named one.</summary>
    private static string MailboxPath(string? mailbox) =>
        string.IsNullOrWhiteSpace(mailbox) ? "/me" : $"/users/{Uri.EscapeDataString(mailbox.Trim())}";

    private static HttpRequestMessage Request(string? mailbox, string pathAndQuery, SecretInput token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Root + MailboxPath(mailbox) + pathAndQuery);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Reveal());
        request.Headers.TryAddWithoutValidation("Prefer", "outlook.body-content-type=\"text\"");
        return request;
    }

    private static DataSourceException Refused(string connection, HttpStatusCode status, string text)
    {
        var code = "unknown";
        try
        {
            using var body = JsonDocument.Parse(text);
            if (body.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("code", out var c)) code = c.GetString() ?? code;
        }
        catch (JsonException ex)
        {
            return new DataSourceException($"Connection '{connection}': Graph answered {(int)status} with a body that is not JSON.", ex);
        }
        return new DataSourceException($"Connection '{connection}': Graph answered {(int)status} ({code}).");
    }
}
