using System.Net;
using System.Text.Json.Nodes;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80c: the webhooks' receiving end — every POST with its headers and StreamResponse, an answer per
/// url, and a url that cannot be reached.</summary>
internal sealed class A2aFakeWebhooks : HttpMessageHandler
{
    private readonly List<A2aWebhookPost> _posts = [];
    private readonly List<A2aWebhookPost> _finished = [];

    public Dictionary<string, HttpStatusCode> Answers { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Unreachable { get; } = new(StringComparer.Ordinal);

    /// <summary>What the receiving end does before it answers a POST — a client that replies from inside its webhook.</summary>
    public Func<A2aWebhookPost, Task>? OnPost { get; set; }

    public IReadOnlyList<A2aWebhookPost> Posts
    {
        get { lock (_posts) return [.. _posts]; }
    }

    /// <summary>What one url had answered, in the order the POSTs finished — a slow one finishes after a fast one.</summary>
    public IReadOnlyList<string> Finished(string url)
    {
        lock (_finished) return [.. _finished.Where(p => p.Url == url).Select(p => p.Said)];
    }

    /// <summary>What one url received, each post as "WORKING" (a statusUpdate) or "task INPUT_REQUIRED".</summary>
    public IReadOnlyList<string> Said(string url) => [.. Posts.Where(p => p.Url == url).Select(p => p.Said)];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject();
        var post = new A2aWebhookPost(url, Header(request, "Authorization"), Header(request, "X-A2A-Notification-Token"),
            request.Content.Headers.ContentType?.MediaType, body);
        lock (_posts) _posts.Add(post);
        if (OnPost is { } onPost) await onPost(post);
        lock (_finished) _finished.Add(post);
        if (Unreachable.Contains(url)) throw new HttpRequestException(HttpRequestError.ConnectionError, $"no route to {url}");
        return new HttpResponseMessage(Answers.GetValueOrDefault(url, HttpStatusCode.OK));
    }

    private static string? Header(HttpRequestMessage request, string name) =>
        request.Headers.TryGetValues(name, out var values) ? values.Single() : null;
}

/// <summary>2026-12-15-4d80c: one POST a webhook received.</summary>
internal sealed record A2aWebhookPost(string Url, string? Authorization, string? Token, string? MediaType, JsonObject Body)
{
    public string Said => Body["statusUpdate"] is { } update
        ? Short(update["status"]!["state"]!.GetValue<string>())
        : $"task {Short(Body["task"]!["status"]!["state"]!.GetValue<string>())}";

    private static string Short(string state) => state.Replace("TASK_STATE_", string.Empty, StringComparison.Ordinal);
}
