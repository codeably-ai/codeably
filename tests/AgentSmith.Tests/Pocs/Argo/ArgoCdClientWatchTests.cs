using System.Net;
using System.Text;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Providers;
using AgentSmith.Infrastructure.Services.Providers.Argo;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Pocs.Argo;

/// <summary>2026-12-17-3524b: the Application watch over Argo CD's newline-delimited stream on a faked HTTP host.</summary>
public sealed class ArgoCdClientWatchTests
{
    private const string Path = "/api/v1/stream/applications";
    private const string Event = """{"result":{"type":"MODIFIED","application":{"status":{"sync":{"status":"Synced"},"health":{"status":"Progressing"}}}}}""";

    private readonly FakeArgoHost _host = new();
    private readonly string _token = FakeArgoHost.Jwt(null);

    [Fact]
    public async Task ArgoCdClient_WatchApplication_YieldsOncePerStreamLine()
    {
        Stream(HttpStatusCode.OK, () => Body($"{Event}\n\n{Event}\n"));

        var states = await Client().WatchApplicationAsync("poc-todo", default).ToListAsync();

        states.Should().HaveCount(2).And.OnlyContain(s => s.SyncStatus == "Synced" && s.HealthStatus == "Progressing");
        var request = _host.Requests.Single();
        request.Url.AbsolutePath.Should().Be(Path);
        request.Url.Query.Should().Be("?name=poc-todo&projects=pocs");
    }

    [Fact]
    public async Task ArgoCdClient_WatchApplication_ErrorLine_EndsTheWatch()
    {
        Stream(HttpStatusCode.OK, () => Body($"{Event}\n{{\"error\":{{\"grpc_code\":7,\"message\":\"permission denied\"}}}}\n{Event}\n"));

        (await Client().WatchApplicationAsync("poc-todo", default).ToListAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task ArgoCdClient_WatchApplication_NotFound_EndsTheWatch() =>
        (await Client().WatchApplicationAsync("poc-todo", default).ToListAsync()).Should().BeEmpty();

    [Fact]
    public async Task ArgoCdClient_WatchApplication_BodyBreaks_IsTransient()
    {
        Stream(HttpStatusCode.OK, () => new BreakingStream(Event + "\n"));
        var seen = new List<ArgoApplicationState>();

        var watch = async () => { await foreach (var state in Client().WatchApplicationAsync("poc-todo", default)) seen.Add(state); };

        (await watch.Should().ThrowAsync<ArgoCdException>()).Which.IsTransient.Should().BeTrue();
        seen.Should().ContainSingle();
    }

    [Fact]
    public async Task ArgoCdClient_WatchApplication_Unauthorized_ThrowsArgoCdException()
    {
        Stream(HttpStatusCode.Unauthorized, () => Body("{}"));

        var watch = async () => await Client().WatchApplicationAsync("poc-todo", default).ToListAsync();

        var refused = (await watch.Should().ThrowAsync<ArgoCdException>()).Which;
        refused.IsRefusal.Should().BeTrue();
        refused.Message.Should().Contain("401").And.NotContain(_token);
    }

    [Fact]
    public void ArgoCdClient_WatchApplication_SendsNothingUntilRead()
    {
        Stream(HttpStatusCode.OK, () => Body(Event));

        _ = Client().WatchApplicationAsync("poc-todo", default);

        _host.Requests.Should().BeEmpty();
    }

    private void Stream(HttpStatusCode status, Func<Stream> body) => _host.Streams[Path] = (status, body);

    private static MemoryStream Body(string text) => new(Encoding.UTF8.GetBytes(text));

    private ArgoCdClient Client() =>
        new(new ArgoCdHttp(_host.Client(), new Uri("https://argocd.poc.example.internal/"), _token, NullLogger.Instance),
            PocsConfigTests.SoundArgo(), _token, TimeProvider.System);
}
