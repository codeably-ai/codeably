using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-11-470db: a Work it out conversation's writer claim — the PoC chat's claim held by a surface: the agent
/// leads, the page is refused with 409 naming it, Take over moves the claim, and the agent is refused afterwards.</summary>
public sealed class DialogWriterClaimTests : IDisposable
{
    private const string DialogId = "d-1";
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"dialog-writer-claim-{Guid.NewGuid():N}.db");

    public DialogWriterClaimTests() => MigratedStoreTemplate.CopyToFile(_path);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task AnAgentLedConversation_RefusesThePage_AndTakeOverMovesTheClaim()
    {
        await SeedAsync(SpecDialogOrigin.Person);

        (await AdmitAsync(TurnSurface.Agent)).Should().BeNull("a free conversation is the first writer's");
        (await LeaderAsync()).Should().Be(DialogWriterClaims.Agent);
        var refused = await AdmitAsync(TurnSurface.Person);
        (await StatusAndErrorAsync(refused!)).Should().Be((409, DialogWriterClaims.Led(DialogWriterClaims.Agent)));

        (await WithAsync(db => Admission(db).TakeOverAsync(DialogId, CancellationToken.None))).Should().BeTrue();

        (await LeaderAsync()).Should().Be(DialogWriterClaims.Person);
        (await AdmitAsync(TurnSurface.Person)).Should().BeNull();
        (await StatusAndErrorAsync((await AdmitAsync(TurnSurface.Agent))!)).Status.Should().Be(409);
    }

    // 2026-12-15-4d80a: MCP talk and A2A share the one agent claim, so the refusal names both.
    [Fact]
    public void Led_ByTheAgent_NamesMcpOrA2a() =>
        DialogWriterClaims.Led(DialogWriterClaims.Agent).Should().StartWith("An agent leads this conversation over MCP or A2A.");

    [Fact]
    public async Task APocConversation_IsNotThisClaimsToJudge()
    {
        await SeedAsync(SpecDialogOrigin.Poc);

        (await AdmitAsync(TurnSurface.Agent)).Should().BeNull();
        (await AdmitAsync(TurnSurface.Person)).Should().BeNull();
        (await WithAsync(db => Admission(db).TakeOverAsync(DialogId, CancellationToken.None))).Should().BeFalse();
    }

    private Task<IResult?> AdmitAsync(TurnSurface surface) =>
        WithAsync(db => Admission(db).AdmitAsync(DialogId, surface, CancellationToken.None));

    private Task<string?> LeaderAsync() => WithAsync(db => Claims(db).LeaderAsync("conv-1", CancellationToken.None));

    private async Task<T> WithAsync<T>(Func<AgentSmithDbContext, Task<T>> act)
    {
        await using var db = Db();
        return await act(db);
    }

    private static DialogWriterAdmission Admission(AgentSmithDbContext db) =>
        new(new SpecDialogSessionRepository(db), Claims(db));

    private static DialogWriterClaims Claims(AgentSmithDbContext db) =>
        new(new PocChatClaimRepository(db, new PocRunGateRepository(db, new InitRunRepository(db, TimeProvider.System), TimeProvider.System)),
            TimeProvider.System);

    private static async Task<(int Status, string? Error)> StatusAndErrorAsync(IResult result)
    {
        var http = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
        http.Response.Body = new MemoryStream();
        await result.ExecuteAsync(http);
        http.Response.Body.Position = 0;
        var body = await JsonDocument.ParseAsync(http.Response.Body);
        return (http.Response.StatusCode, body.RootElement.GetProperty("error").GetString());
    }

    private async Task SeedAsync(string origin)
    {
        await using var db = Db();
        db.Add(new SpecDialogSession
        {
            SessionId = "conv-1", Platform = DispatcherDefaults.PlatformDashboard, ThreadId = DialogId, ChannelId = DialogId,
            UserId = "ann", Project = "alpha", Origin = origin,
        });
        await db.SaveChangesAsync();
    }

    private AgentSmithDbContext Db() =>
        new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite($"Data Source={_path};Default Timeout=30").Options);
}
