using AgentSmith.Server.Contracts;
using StackExchange.Redis;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-08-c513a: the busy marks as a Redis set per thread; taking one reads and deletes it in one step. The
/// connection is resolved on first use, so composing the chat services never connects (RedisExtensions' lazy rule).</summary>
internal sealed class RedisChatBusyMarks(IServiceProvider services) : IChatBusyMarks
{
    private IConnectionMultiplexer Redis => services.GetRequiredService<IConnectionMultiplexer>();

    private const string Take = "local m = redis.call('SMEMBERS', KEYS[1]) redis.call('DEL', KEYS[1]) return m";

    public async Task AddAsync(string key, string messageId, TimeSpan lapse, CancellationToken ct)
    {
        var db = Redis.GetDatabase();
        await db.SetAddAsync(key, messageId);
        await db.KeyExpireAsync(key, lapse);
    }

    public Task<bool> StandsAsync(string key, CancellationToken ct) => Redis.GetDatabase().KeyExistsAsync(key);

    public async Task<IReadOnlyList<string>> TakeAsync(string key, CancellationToken ct)
    {
        var taken = await Redis.GetDatabase().ScriptEvaluateAsync(Take, [key]);
        return taken.IsNull ? [] : ((RedisResult[])taken!).Select(r => (string)r!).ToList();
    }
}
