using System.Net;
using System.Text.Json.Nodes;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-07-dce3b: a private reply reaches the person's direct chat with the bot, and only then the thread gets the
/// pointer; any failure, a timeout included, is false and leaves the thread alone.
/// </summary>
public sealed class ChatPrivateReplyAdapterTests
{
    private static readonly ChatPrivateAddress Ada = new(new ChatAccount("teams", "29:ada", "Ada"), "tenant-1");
    private readonly RecordingHttpHandler _http = new();
    private readonly TeamsServiceUrls _urls = new();

    [Fact]
    public async Task SlackThreadAdapter_PostPrivately_SendsADirectMessageAndPostsThePointer()
    {
        var sent = await Slack().PostPrivatelyAsync(
            new ChatThread("slack", "C1", "1700.01", "U1"), new ChatPrivateAddress(new ChatAccount("slack", "U1")), "the answer", "see DM", default);

        sent.Should().BeTrue();
        _http.Requests.Select(r => r.Url.Split('/')[^1]).Should().Equal("conversations.open", "chat.postMessage", "chat.postMessage");
        _http.Requests[0].Body.Should().Contain("\"users\":\"U1\"");
        _http.Requests[1].Body.Should().Contain("\"channel\":\"D1\"").And.Contain("the answer").And.NotContain("thread_ts\":\"1700");
        _http.Requests[2].Body.Should().Contain("\"channel\":\"C1\"").And.Contain("see DM").And.Contain("\"thread_ts\":\"1700.01\"");
    }

    [Fact]
    public async Task SlackThreadAdapter_PostPrivatelyTimesOut_ReturnsFalse()
    {
        _http.Answer = url => url.EndsWith("chat.postMessage") ? throw new TaskCanceledException("timeout") : null;

        var sent = await Slack().PostPrivatelyAsync(
            new ChatThread("slack", "C1", "1700.01", "U1"), new ChatPrivateAddress(new ChatAccount("slack", "U1")), "the answer", "see DM", default);

        sent.Should().BeFalse();
        _http.Requests.Should().HaveCount(2, "no pointer follows an answer that did not arrive");
    }

    [Fact]
    public async Task TeamsThreadAdapter_PostPrivately_CreatesThePersonalChatAndPostsThePointer()
    {
        _http.Answer = url => url.EndsWith("/v3/conversations") ? Json("""{"id":"a:personal"}""") : null;

        var sent = await Teams().PostPrivatelyAsync(Thread(), Ada, "the answer", "Ada, see our chat.", default);

        sent.Should().BeTrue();
        var created = _http.Requests.Single(r => r.Url == "https://smba.example/emea/v3/conversations");
        created.Body.Should().Contain("\"id\":\"28:app\"").And.Contain("\"id\":\"29:ada\"").And.Contain("\"id\":\"tenant-1\"");
        _http.Requests.Should().Contain(r => r.Url == "https://smba.example/emea/v3/conversations/a:personal/activities" && r.Body.Contains("the answer"));
        _http.Requests.Should().Contain(r => r.Url == "https://smba.example/emea/v3/conversations/19:conv/activities" && r.Body.Contains("see our chat"));
    }

    [Fact]
    public async Task TeamsThreadAdapter_CreateConversationThrows_ReturnsFalse()
    {
        _http.Answer = url => url.EndsWith("/v3/conversations") ? throw new TaskCanceledException("timeout") : null;

        (await Teams().PostPrivatelyAsync(Thread(), Ada, "the answer", "pointer", default)).Should().BeFalse();
        _http.Requests.Should().NotContain(r => r.Url.EndsWith("/activities"));
    }

    [Fact]
    public async Task TeamsThreadAdapter_SendReturnsNull_ReturnsFalseAndPostsNoPointer()
    {
        _http.Answer = url => url.EndsWith("/activities") ? new HttpResponseMessage(HttpStatusCode.Forbidden) : null;

        (await Teams().PostPrivatelyAsync(Thread(), Ada, "the answer", "pointer", default)).Should().BeFalse();
        _http.Requests.Should().ContainSingle(r => r.Url.EndsWith("/activities"), "the reply was tried once, the pointer never");
    }

    [Fact]
    public void TeamsActivitySender_Tenant_ReadsChannelDataTenant() =>
        TeamsActivitySender.Tenant(JsonNode.Parse("""{"channelData":{"tenant":{"id":"tenant-1"}}}""")!).Should().Be("tenant-1");

    private static ChatThread Thread() => new("teams", "19:conv", "19:conv", "29:ada", "https://smba.example/emea/");

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private SlackThreadAdapter Slack() => new(
        new SlackApiClient(new HttpClient(_http), new SlackAdapterOptions { BotToken = "t" }, NullLogger<SlackApiClient>.Instance),
        new SlackTypedQuestionBlockBuilder(), new SlackMessageBlockBuilder(), NullLogger<SlackThreadAdapter>.Instance);

    private TeamsThreadAdapter Teams()
    {
        var options = new TeamsAdapterOptions { AppId = "app", AppPassword = "p" };
        var api = new TeamsApiClient(new HttpClient(_http), new BotFrameworkTokenProvider(new HttpClient(_http), options),
            _urls, NullLogger<TeamsApiClient>.Instance);
        return new TeamsThreadAdapter(api, _urls, new TeamsCardBuilder(new TeamsQuestionCardBuilder(), new TeamsStatusCardBuilder()),
            options, NullLogger<TeamsThreadAdapter>.Instance);
    }
}
