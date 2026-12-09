using AgentSmith.Server.Contracts;
using StackExchange.Redis;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-08-c513a: the busy marks as a Redis set per thread; adding one sets its expiry in the same step, and
/// taking one reads and deletes it in one step. The connection is resolved on first use, so composing the chat
/// services never connects (RedisExtensions' lazy rule).</summary>
internal sealed class RedisChatBusyMarks(IServiceProvider services) : IChatBusyMarks
{
    internal const string Add = "redis.call('SADD', KEYS[1], ARGV[1]) redis.call('PEXPIRE', KEYS[1], ARGV[2]) return 1";
    internal const string Take = "local m = redis.call('SMEMBERS', KEYS[1]) redis.call('DEL', KEYS[1]) return m";

    private IConnectionMultiplexer Redis => services.GetRequiredService<IConnectionMultiplexer>();

    public Task AddAsync(string key, string messageId, TimeSpan lapse, CancellationToken ct) =>
        Redis.GetDatabase().ScriptEvaluateAsync(Add, [key], [messageId, (long)lapse.TotalMilliseconds]);

    public Task<bool> StandsAsync(string key, CancellationToken ct) => Redis.GetDatabase().KeyExistsAsync(key);

    public async Task<IReadOnlyList<string>> TakeAsync(string key, CancellationToken ct)
    {
        var taken = await Redis.GetDatabase().ScriptEvaluateAsync(Take, [key]);
        return taken.IsNull ? [] : ((RedisResult[])taken!).Select(r => (string)r!).ToList();
    }
}
