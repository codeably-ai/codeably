using System.Net;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: the HTTP boundary to Entra and Graph, stubbed — every request recorded (its decoded address,
/// its form body and its Authorization header), every answer chosen per request. Nothing leaves the test.</summary>
internal sealed class StubHttp : HttpMessageHandler
{
    public List<StubRequest> Requests { get; } = [];

    public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => Json("{}");

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json) };

    /// <summary>2026-12-21-09b1a: the synchronous send EntraPrincipalTokens uses, answered the same way.</summary>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        SendAsync(request, cancellationToken).GetAwaiter().GetResult();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : Uri.UnescapeDataString((await request.Content.ReadAsStringAsync(cancellationToken)).Replace('+', ' '));
        lock (Requests)
            Requests.Add(new StubRequest(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri), body,
                request.Headers.Authorization?.ToString(), request.Headers.TryGetValues("Prefer", out var prefer) ? string.Join(",", prefer) : null));
        return Answer(request);
    }
}

internal sealed record StubRequest(string Url, string Body, string? Authorization, string? Prefer);
