using AgentSmith.Server.Services.ChatThreads;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using StackExchange.Redis;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>2026-12-08-c513a: the busy marks in Redis — the expiry set with the add, the take one read-and-delete.</summary>
public sealed class RedisChatBusyMarksTests
{
    private readonly Mock<IDatabase> _db = new();

    private RedisChatBusyMarks Marks()
    {
        var redis = new Mock<IConnectionMultiplexer>();
        redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(_db.Object);
        return new RedisChatBusyMarks(new ServiceCollection().AddSingleton(redis.Object).BuildServiceProvider());
    }

    [Fact]
    public async Task RedisChatBusyMarks_Add_SetsTheExpiryInTheSameScript()
    {
        await Marks().AddAsync("k", "1700.01", TimeSpan.FromHours(24), default);

        RedisChatBusyMarks.Add.Should().Contain("SADD").And.Contain("PEXPIRE");
        _db.Verify(d => d.ScriptEvaluateAsync(RedisChatBusyMarks.Add,
            It.Is<RedisKey[]>(k => k.Single() == "k"),
            It.Is<RedisValue[]>(v => v[0] == "1700.01" && (long)v[1] == 86_400_000), It.IsAny<CommandFlags>()));
    }

    [Fact]
    public async Task RedisChatBusyMarks_Take_ReadsAndDeletesInOneScript()
    {
        _db.Setup(d => d.ScriptEvaluateAsync(RedisChatBusyMarks.Take, It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create([RedisResult.Create((RedisValue)"a"), RedisResult.Create((RedisValue)"b")]));

        var taken = await Marks().TakeAsync("k", default);

        taken.Should().Equal("a", "b");
        RedisChatBusyMarks.Take.Should().Contain("SMEMBERS").And.Contain("DEL");
    }

    [Fact]
    public async Task RedisChatBusyMarks_TakeOfNoMark_IsEmpty()
    {
        _db.Setup(d => d.ScriptEvaluateAsync(RedisChatBusyMarks.Take, It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create(Array.Empty<RedisResult>()));

        (await Marks().TakeAsync("k", default)).Should().BeEmpty();
    }
}
