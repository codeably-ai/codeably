using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace AgentSmith.Sandbox.Wire;

/// <summary>
/// 2026-12-11-f9c6b: wakes a waiter on the sandbox bus as soon as the other side publishes that it pushed, so a step
/// or a result no longer waits out a poll interval. The lists stay the data path and polling stays the fallback: a
/// Redis or a per-job user without pub/sub, an older peer that never publishes, or a lost message only costs the
/// interval, as before. Subscribe BEFORE the first pop; the signal is latched, so a publish that lands between an
/// empty pop and the wait is not lost. Compiled into the agent and, linked, into the server: Sandbox.Wire carries no
/// Redis dependency, because Contracts references it.
/// </summary>
internal sealed class RedisWake : IAsyncDisposable
{
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly ISubscriber? _subscriber;
    private readonly RedisChannel _channel;
    private readonly Action<RedisChannel, RedisValue> _handler;

    private RedisWake(ISubscriber? subscriber, RedisChannel channel)
    {
        _subscriber = subscriber;
        _channel = channel;
        _handler = (_, _) => Set();
    }

    /// <summary>True when the subscription is in place; false means the waiter polls.</summary>
    public bool Subscribed { get; private set; }

    /// <summary>Subscribes to <paramref name="channel"/>; never throws — a refusal leaves a wake that only times out.</summary>
    public static async Task<RedisWake> SubscribeAsync(IConnectionMultiplexer multiplexer, string channel, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(multiplexer);
        var wake = new RedisWake(SubscriberOf(multiplexer), RedisChannel.Literal(channel));
        await wake.StartAsync(logger);
        return wake;
    }

    /// <summary>True when a publish arrived since the last wait; false after <paramref name="fallback"/>.</summary>
    public Task<bool> WaitAsync(TimeSpan fallback, CancellationToken cancellationToken) =>
        _signal.WaitAsync(fallback, cancellationToken);

    /// <summary>Tells the waiter on <paramref name="channel"/> that something was pushed. Fire and forget: no round
    /// trip is waited for, and a refusal (an older per-job user) or a missing subscriber changes nothing.</summary>
    public static void Publish(IConnectionMultiplexer multiplexer, string channel)
    {
        ArgumentNullException.ThrowIfNull(multiplexer);
        try
        {
            SubscriberOf(multiplexer)?.Publish(RedisChannel.Literal(channel), RedisValue.EmptyString, CommandFlags.FireAndForget);
        }
        catch (RedisException)
        {
            // The waiter polls; nothing to report per push.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Subscribed) await UnsubscribeAsync();
        _signal.Dispose();
    }

    private async Task StartAsync(ILogger logger)
    {
        if (_subscriber is null) return;
        try
        {
            await _subscriber.SubscribeAsync(_channel, _handler);
            Subscribed = true;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogInformation("Sandbox bus: no wake on {Channel} ({Reason}); polling instead", (string?)_channel, ex.Message);
            await UnsubscribeAsync(); // a refused subscription is not re-sent on every reconnect
        }
    }

    private async Task UnsubscribeAsync()
    {
        try
        {
            await _subscriber!.UnsubscribeAsync(_channel, _handler, CommandFlags.FireAndForget);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or ObjectDisposedException)
        {
            // Disposing: the connection may be gone already.
        }
    }

    private void Set()
    {
        if (_signal.CurrentCount > 0) return;
        try
        {
            _signal.Release();
        }
        catch (Exception ex) when (ex is SemaphoreFullException or ObjectDisposedException)
        {
            // Already latched, or the waiter is gone.
        }
    }

    private static ISubscriber? SubscriberOf(IConnectionMultiplexer multiplexer)
    {
        try
        {
            return multiplexer.GetSubscriber();
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }
}
