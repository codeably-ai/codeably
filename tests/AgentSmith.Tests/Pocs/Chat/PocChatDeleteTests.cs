using System.Security.Claims;
using System.Security.Cryptography;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-12-7fb3: a person deletes an open PoC chat that shaped no PoC, over the real store — through Work it
/// out's delete, so only its opener, never while a turn runs, and never a chat bound to a PoC.</summary>
public sealed class PocChatDeleteTests : IDisposable
{
    private const string Platform = "dashboard";
    private const string Owner = "person-a";

    private readonly SqliteConnection _connection;
    private readonly AgentSmithDbContext _context;
    private readonly SpecDialogSessionRepository _repository;
    private readonly SpecDialogSessionManager _sessions;
    private readonly SpecDialogTurnGate _gate = new(TimeProvider.System);

    public PocChatDeleteTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _context = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        MigratedStoreTemplate.CopyInto(_context);
        _repository = new SpecDialogSessionRepository(_context);
        _sessions = new SpecDialogSessionManager(_repository, BoundSessionNudges.Quiet(_repository), AgentSmith.Tests.Sandbox.Holds.None(),
            TimeProvider.System, NullLogger<SpecDialogSessionManager>.Instance);
    }

    [Fact]
    public async Task Delete_MyUnshapedChat_RemovesItFromTheOpenChats()
    {
        await OpenAsync("d-1");

        StatusOf(await DeleteAsync("d-1", Owner)).Should().Be(StatusCodes.Status204NoContent);

        _context.ChangeTracker.Clear();
        (await new PocChatSessionRepository(_context).OpenUnshapedOfAsync(Platform, Owner, CancellationToken.None)).Should().BeEmpty();
        (await SessionCountAsync()).Should().Be(0, "a deleted chat is gone, not closed");
    }

    [Fact]
    public async Task Delete_MyUnshapedChat_TakesItsA2aPushConfigsAndTheirSealedValuesAlong()
    {
        var session = await OpenAsync("d-1");
        var vault = new StoredSecretRepository(_context, new MasterKeyRing(name => name == MasterKeyRing.Variable
            ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) : null), new SecretEnvelope(), TimeProvider.System);
        var configs = new A2aPushConfigRepository(_context);
        var config = await configs.AddAsync(new A2aPushConfig
        {
            ConfigId = "p-1", SessionId = session, DialogId = "d-1", Registrant = Owner, Url = "https://93.184.216.34/hook",
        }, default);
        await vault.SetAsync(SecretScope.A2aPush(config.Id), A2aPushSecretValues.Token, new SecretInput("tok-1"), Owner, default);

        StatusOf(await DeleteAsync("d-1", Owner, Deleter(configs, vault))).Should().Be(StatusCodes.Status204NoContent);

        _context.ChangeTracker.Clear();
        (await _context.Set<A2aPushConfig>().AnyAsync()).Should().BeFalse("a webhook goes with the chat it was registered on");
        (await _context.Set<StoredSecret>().AnyAsync()).Should().BeFalse("and so do its sealed values");
    }

    [Theory]
    [InlineData("someone else's chat")]
    [InlineData("a chat bound to a PoC")]
    [InlineData("a Work it out conversation")]
    [InlineData("an unknown id")]
    public async Task Delete_AnythingElse_Answers204AndDeletesNothing(string what)
    {
        await OpenAsync("d-1", origin: what == "a Work it out conversation" ? SpecDialogOrigin.Person : SpecDialogOrigin.Poc,
            pocId: what == "a chat bound to a PoC" ? 7 : null);

        var result = await DeleteAsync(what == "an unknown id" ? "d-2" : "d-1", what == "someone else's chat" ? "person-b" : Owner);

        StatusOf(result).Should().Be(StatusCodes.Status204NoContent);
        (await SessionCountAsync()).Should().Be(1, what);
    }

    [Fact]
    public async Task Delete_WhileATurnRuns_Answers409AndDeletesNothing()
    {
        var session = await OpenAsync("d-1");
        _gate.TryEnterTurn(session).Should().BeTrue();

        StatusOf(await DeleteAsync("d-1", Owner)).Should().Be(StatusCodes.Status409Conflict);
        (await SessionCountAsync()).Should().Be(1);
    }

    private async Task<string> OpenAsync(string dialogId, string origin = SpecDialogOrigin.Poc, long? pocId = null)
    {
        var job = (await _sessions.OpenAsync(Platform, dialogId, dialogId, Owner,
            new ActiveScope { Project = "poc-a", Repos = [] }, CancellationToken.None)).JobId;
        await _context.Set<SpecDialogSession>().Where(s => s.SessionId == job)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Origin, origin).SetProperty(s => s.PocId, pocId));
        _context.ChangeTracker.Clear();
        return job;
    }

    private Task<IResult> DeleteAsync(string dialogId, string caller, SpecDialogConversationDeleter? deleter = null) =>
        PocChatEndpoints.DeleteAsync(dialogId, new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", caller)], "test")), _repository,
            new SpecDialogOwnership(_repository), _gate, new SpecDialogOperatorInbox(_gate), deleter ?? Deleter(),
            AgentSmith.Tests.Sandbox.Holds.None(), CancellationToken.None);

    private SpecDialogConversationDeleter Deleter(A2aPushConfigRepository? configs = null, StoredSecretRepository? vault = null) =>
        new(_context, _repository, new DialogueAnswerRepository(_context, new SqliteUniqueViolationTranslator()),
            new ReferenceFileRepository(_context), new ApprovedSeriesRepository(_context), new SpecDialogThreadRepository(_context),
            pushConfigs: configs, vault: vault);

    private static int StatusOf(IResult result) =>
        result.Should().BeAssignableTo<IStatusCodeHttpResult>().Which.StatusCode ?? throw new InvalidOperationException("no status code");

    private async Task<int> SessionCountAsync()
    {
        _context.ChangeTracker.Clear();
        return await _context.Set<SpecDialogSession>().AsNoTracking().CountAsync();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
