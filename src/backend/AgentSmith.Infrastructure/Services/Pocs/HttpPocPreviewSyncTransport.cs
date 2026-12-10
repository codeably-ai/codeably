using System.Net.Http.Headers;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Pocs;

/// <summary>
/// 2026-12-07-77d3e: POSTs a sync tar to a preview on its own HTTP client (<see cref="ClientName"/>: no redirects, dialled
/// through <see cref="PocAddressDial"/> like the address check), with the preview's POC_SYNC_TOKEN as bearer. The answer's
/// body is read only to say what the dev server did or refused.
/// </summary>
public sealed class HttpPocPreviewSyncTransport(IHttpClientFactory clients, ILogger<HttpPocPreviewSyncTransport> logger) : IPocPreviewSyncTransport
{
    public const string ClientName = "poc-preview-sync";
    private const int SaidMaxChars = 400; // not a limit: how much of the dev server's answer a sentence quotes

    public Task<PocPreviewSyncAnswer> PostAsync(Uri url, string token, byte[] tar, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(tar);
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(tar) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-tar");
        return SendAsync(request, url, token, ct);
    }

    public Task<PocPreviewSyncAnswer> StatusAsync(Uri url, string token, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        return SendAsync(new HttpRequestMessage(HttpMethod.Get, url), url, token, ct);
    }

    private async Task<PocPreviewSyncAnswer> SendAsync(HttpRequestMessage message, Uri url, string token, CancellationToken ct)
    {
        try
        {
            using var request = message;
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await clients.CreateClient(ClientName).SendAsync(request, ct);
            var said = await response.Content.ReadAsStringAsync(ct);
            return new PocPreviewSyncAnswer((int)response.StatusCode, said.Length > SaidMaxChars ? said[..SaidMaxChars] : said);
        }
        catch (HttpRequestException ex)
        {
            logger.LogInformation(ex, "The preview sync to {Url} gave no answer", url);
            return new PocPreviewSyncAnswer(null, ex.Message);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogInformation(ex, "The preview sync to {Url} timed out", url);
            return new PocPreviewSyncAnswer(null, "no answer in time");
        }
    }
}
