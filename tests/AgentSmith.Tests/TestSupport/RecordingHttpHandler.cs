namespace AgentSmith.Tests.TestSupport;

/// <summary>
/// Records every request a chat API client sends and answers with one body that satisfies
/// Slack (ok, and a channel for conversations.open), the Bot Framework token endpoint (access_token) and a Teams
/// activity post or created conversation (id). 2026-12-07-dce3b: <see cref="Answer"/> overrides the answer by URL — a
/// response of its own, or an exception it throws.
/// </summary>
internal sealed class RecordingHttpHandler : HttpMessageHandler
{
    public List<(string Url, string Body)> Requests { get; } = [];

    public Func<string, HttpResponseMessage?>? Answer { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Requests) Requests.Add((request.RequestUri!.ToString(), body));
        return Answer?.Invoke(request.RequestUri!.ToString()) ?? new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"ok\":true,\"access_token\":\"token\",\"expires_in\":3600,\"id\":\"act-1\",\"channel\":{\"id\":\"D1\"}}"),
        };
    }
}
