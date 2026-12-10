using System.Diagnostics;
using System.Net.Http.Headers;
using AgentSmith.Contracts.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services;

/// <summary>
/// Executes authenticated HTTP probe requests for active API security skills.
/// Handles 401 responses by requesting re-authentication via a callback.
/// 2026-12-10-0e50c: what ApiProbe sends through; its client follows no redirect (a redirect is answered, never
/// followed, so a request cannot leave the target) — see <see cref="CreateClient"/>.
/// </summary>
public sealed class HttpProbeRunner(
    HttpClient httpClient,
    ILogger<HttpProbeRunner> logger)
{
    /// <summary>
    /// Executes a probe request with the persona's bearer token.
    /// If a 401 is received, calls <paramref name="reAuthCallback"/> for a new token
    /// and retries once.
    /// </summary>
    public async Task<HttpProbeResult> ProbeAsync(
        string persona,
        string method,
        string url,
        string? bearerToken,
        string? requestBody,
        Func<string, Task<string?>>? reAuthCallback,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? requestHeaders = null)
    {
        var result = await ExecuteProbeAsync(persona, method, url, bearerToken, requestBody, requestHeaders, cancellationToken);

        if (result.StatusCode == 401 && reAuthCallback is not null)
        {
            logger.LogInformation("HTTP 401 for persona '{Persona}' — attempting re-auth", persona);

            var newToken = await reAuthCallback(persona);
            if (newToken is not null)
            {
                result = await ExecuteProbeAsync(persona, method, url, newToken, requestBody, requestHeaders, cancellationToken);
                logger.LogInformation("Re-auth for '{Persona}' succeeded, retry returned {Status}", persona, result.StatusCode);
            }
            else
            {
                logger.LogWarning("Re-auth for persona '{Persona}' failed — returning original 401 result", persona);
            }
        }

        return result;
    }

    private async Task<HttpProbeResult> ExecuteProbeAsync(
        string persona, string method, string url, string? bearerToken,
        string? requestBody, IReadOnlyDictionary<string, string>? requestHeaders, CancellationToken cancellationToken)
    {
        var httpMethod = new HttpMethod(method.ToUpperInvariant());
        using var request = new HttpRequestMessage(httpMethod, url);

        if (!string.IsNullOrWhiteSpace(bearerToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

        if (requestBody is not null && httpMethod != HttpMethod.Get)
            request.Content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");
        foreach (var (name, value) in requestHeaders ?? new Dictionary<string, string>())
            if (!request.Headers.TryAddWithoutValidation(name, value))
                request.Content?.Headers.TryAddWithoutValidation(name, value);

        var sw = Stopwatch.StartNew();

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            sw.Stop();

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var headers = response.Headers
                .Concat(response.Content.Headers)
                .ToDictionary(
                    h => h.Key,
                    h => string.Join(", ", h.Value),
                    StringComparer.OrdinalIgnoreCase);

            return new HttpProbeResult(
                persona, method.ToUpperInvariant(), url,
                (int)response.StatusCode, headers, body, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogWarning(ex, "Probe failed: {Method} {Url} for persona '{Persona}'", method, url, persona);

            return new HttpProbeResult(
                persona, method.ToUpperInvariant(), url,
                0, new Dictionary<string, string>(),
                $"Probe error: {ex.Message}", sw.ElapsedMilliseconds);
        }
    }

    /// <summary>2026-12-10-0e50c: the probe client. It follows no redirect, so every request lands on the URL it was
    /// built for; it accepts the target's certificate as SwaggerProvider does, because the operator named the target
    /// and a local or internal one often serves a self-signed certificate. Each request carries its own timeout.</summary>
    public static HttpClient CreateClient() =>
        new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
        })
        { Timeout = Timeout.InfiniteTimeSpan };
}
