using System.Collections.Concurrent;
using System.Text;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace AgentSmith.Tests.Server.SlackEvents;

/// <summary>
/// 2026-12-07-dce3c: a Slack event delivered again with the same event_id starts one front-desk turn; the retry is
/// answered 200, reported as retry-duplicate and neither logged nor emitted as actioned.
/// </summary>
public sealed class SlackEventDedupTests : IDisposable
{
    private readonly Mock<IChatFrontDesk> _desk = new();
    private readonly ConcurrentQueue<ChatMessageReceivedEvent> _events = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly TaskCompletionSource _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ServiceProvider _services;
    private int _turns;

    public SlackEventDedupTests()
    {
        _desk.Setup(d => d.TakeAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>()))
            .Callback(() => { Interlocked.Increment(ref _turns); _taken.TrySetResult(); }).Returns(Task.CompletedTask);
        var publisher = new Mock<ISystemEventPublisher>();
        publisher.Setup(p => p.PublishAsync(It.IsAny<SystemEvent>(), It.IsAny<CancellationToken>()))
            .Callback<SystemEvent, CancellationToken>((e, _) => _events.Enqueue((ChatMessageReceivedEvent)e)).Returns(Task.CompletedTask);
        _services = new ServiceCollection()
            .AddLogging(l => l.AddProvider(_logs))
            .AddSingleton(new SlackAdapterOptions { SigningSecret = SlackSignedRequests.Secret })
            .AddSingleton(publisher.Object)
            .AddSingleton<IRedisClaimLock>(new ClosedTicketFollowUps.InMemoryLock())
            .AddSingleton<SlackEventReceipts>()
            .AddSingleton(_desk.Object)
            .AddSingleton(Mock.Of<IChatLinkOffer>())
            .AddScoped(_ => new ChatThreadAdapters([], Microsoft.Extensions.Logging.Abstractions.NullLogger<ChatThreadAdapters>.Instance))
            .AddScoped<SlackMessageDispatcher>()
            .BuildServiceProvider();
    }

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task SlackEvents_SameEventIdTwice_DispatchesOnce()
    {
        await DeliverAsync("Ev1");
        await DeliverAsync("Ev1");

        await _taken.Task.OrHang("the front desk takes the event");
        _turns.Should().Be(1);
        _events.Select(e => e.SkipReason).Should().Equal(null, "retry-duplicate");
    }

    [Fact]
    public async Task SlackEvents_Duplicate_IsNotLoggedOrEmittedAsActioned()
    {
        await DeliverAsync("Ev1");
        await DeliverAsync("Ev1");
        await _taken.Task.OrHang("the front desk takes the event");

        _events.Count(e => e.Actioned).Should().Be(1);
        _logs.Entries.Count(e => e.Message.StartsWith("Dispatching Slack message")).Should().Be(1);
    }

    [Fact]
    public async Task SlackEvents_RetryAfterFirstAnswered_IsSkippedAsRetryDuplicate()
    {
        (await DeliverAsync("Ev1")).Should().Be(StatusCodes.Status200OK);
        await _taken.Task.OrHang("the front desk takes the event");

        (await DeliverAsync("Ev1", retryNum: "1")).Should().Be(StatusCodes.Status200OK);

        _events.Last().SkipReason.Should().Be("retry-duplicate");
        _logs.Entries.Should().Contain(e => e.Level == LogLevel.Information && e.Message.Contains("Ev1") && e.Message.Contains("retry 1"));
        _turns.Should().Be(1);
    }

    [Fact]
    public async Task SlackEvents_NoEventId_IsDispatched()
    {
        await DeliverAsync(null);
        await DeliverAsync(null);

        await _taken.Task.OrHang("the front desk takes the event");
        _events.Should().HaveCount(2).And.OnlyContain(e => e.Actioned, "an event without an id is dispatched as before");
    }

    private async Task<int> DeliverAsync(string? eventId, string? retryNum = null)
    {
        var id = eventId is null ? string.Empty : $"\"event_id\":\"{eventId}\",";
        var body = $$$"""
            {"type":"event_callback",{{{id}}}"authorizations":[{"user_id":"UBOT"}],
             "event":{"type":"app_mention","user":"U1","text":"<@UBOT> what's open?","channel":"C1","channel_type":"channel","ts":"1.1"}}
            """;
        var ctx = new DefaultHttpContext { RequestServices = _services };
        SlackSignedRequests.Sign(ctx.Request, body);
        if (retryNum is not null) ctx.Request.Headers["X-Slack-Retry-Num"] = retryNum;
        ctx.Response.Body = new MemoryStream();
        var result = await SlackEventEndpointHandler.HandleAsync(ctx);
        await result.ExecuteAsync(ctx);
        return ctx.Response.StatusCode;
    }
}
