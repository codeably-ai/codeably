using AgentSmith.Application.Models;
using System.Net;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Services.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the preview's own secrets are minted once into its scope and reused; the sync transport posts the tar
/// with the bearer token and says what the dev server answered, or that nothing answered; the database store reads and
/// writes the preview columns through a scope per call.
/// </summary>
public sealed class PocPreviewServicesTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"poc-preview-store-{Guid.NewGuid():N}.db");

    public PocPreviewServicesTests() => MigratedStoreTemplate.CopyToFile(_path);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task Secrets_MintTheSyncTokenAndViewKeyOnce_InThePreviewsScope()
    {
        var vault = new Mock<ISecretVault>();
        var secrets = Secrets(vault, PocVariableValues.None);

        var (values, refused) = await secrets.EnsureAsync(PreviewRig.Subject(), PocsConfigTests.Sound().Targets[0], "run-1", default);

        refused.Should().BeNull();
        values!.Keys.Should().BeEquivalentTo([PocPreviewSecretNames.SyncToken, PocPreviewSecretNames.ViewKey]);
        values.Values.Should().OnlyContain(v => v.Length == 64);
        vault.Verify(v => v.SetAsync(SecretScope.PocPreview(7), It.IsAny<string>(), It.IsAny<SecretInput>(), PocPreviewSecrets.Actor,
            It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Secrets_HeldTokens_AreReused_AndNothingIsWritten()
    {
        var vault = new Mock<ISecretVault>();
        var held = new PocVariableValues(new Dictionary<string, SecretInput>
        {
            [PocPreviewSecretNames.SyncToken] = new(new string('a', 64)), [PocPreviewSecretNames.ViewKey] = new(new string('b', 64)),
        }, new Dictionary<string, string>());

        var (values, _) = await Secrets(vault, held).EnsureAsync(PreviewRig.Subject(), PocsConfigTests.Sound().Targets[0], "run-1", default);

        values![PocPreviewSecretNames.ViewKey].Reveal().Should().Be(new string('b', 64));
        vault.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Transport_PostsTheTarWithTheBearer_AndQuotesTheAnswer()
    {
        var handler = new AnsweringHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("synced 2") });

        var answer = await Transport(handler).PostAsync(new Uri("https://shop-preview.poc.example.internal/__codeably/sync"), "tok", [1, 2], default);

        (answer.Succeeded, answer.Status, answer.Said).Should().Be((true, 200, "synced 2"));
        handler.Seen.Should().ContainSingle().Which.Should().Be(("Bearer tok", "application/x-tar"));
    }

    // 2026-12-10-0bcea: the status is a GET with the same bearer.
    [Fact]
    public async Task Transport_AsksTheStatusWithTheBearer()
    {
        var methods = new List<string>();
        var handler = new AnsweringHandler(request =>
        {
            methods.Add(request.Method.Method);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"state":"ready"}""") };
        });

        var answer = await Transport(handler).StatusAsync(new Uri("https://shop-preview.poc.example.internal/__codeably/sync/status"), "tok", default);

        (answer.Status, answer.Said).Should().Be(((int?)200, """{"state":"ready"}"""));
        methods.Should().Equal("GET");
        handler.Seen.Should().ContainSingle().Which.Item1.Should().Be("Bearer tok");
    }

    [Fact]
    public async Task Transport_NoAnswer_IsSaid_NotThrown()
    {
        var handler = new AnsweringHandler(_ => throw new HttpRequestException("connection refused"));

        var answer = await Transport(handler).PostAsync(new Uri("https://x.example.internal/__codeably/sync"), "tok", [], default);

        (answer.Succeeded, answer.Status, answer.Said).Should().Be((false, (int?)null, "connection refused"));
    }

    [Fact]
    public async Task DbStore_ReadsRecordsTouchesAndForgets_ThroughAScopePerCall()
    {
        long id;
        await using (var db = Db()) id = (await PocRows.AddAsync(db, PocRows.Poc("store-app", "poc-ann"))).Id;
        var store = Store();

        await store.RecordAsync(id, PocPreviewStates.Awake, "1.0.0", default);
        await store.TouchAsync(id, default);
        var read = await store.ReadAsync(id, default);
        (await store.HolderAsync("main", "free", "free", id, default)).Should().BeNull();
        await store.ForgetAsync(id, default);

        (read!.PreviewState, read.PreviewTemplateVersion, read.PreviewActiveAtTicks is > 0).Should().Be((PocPreviewStates.Awake, "1.0.0", true));
        (await store.ReadAsync(id, default))!.PreviewState.Should().BeNull();
    }

    // 2026-12-21-20d2, characterised before the move: a PoC never woken reads no preview, its removal takes the gate, and
    // forgetting it changes nothing.
    [Fact]
    public async Task DbStore_ANeverWokenPoc_ReadsNoPreview_ItsRemovalTakesTheGate_AndForgetChangesNothing()
    {
        long id;
        await using (var db = Db()) id = (await PocRows.AddAsync(db, PocRows.Poc("never-app", "poc-ann"))).Id;
        var store = Store();

        var read = await store.ReadAsync(id, default);
        var taken = await store.ClaimForRunAsync(id, "remove-1", TimeSpan.FromMinutes(3), default);
        await store.ForgetAsync(id, default);

        (read!.PreviewState, read.PreviewActiveAtTicks, read.PreviewTemplateVersion, read.PreviewOrigin)
            .Should().Be(((string?)null, (long?)null, (string?)null, (string?)null));
        taken.Should().BeNull();
        (await store.ClaimForRunAsync(id, "remove-1", TimeSpan.FromMinutes(3), default)).Should().BeNull("it is already its");
        (await store.ReadAsync(id, default))!.PreviewState.Should().BeNull();
        (await store.ReadAsync(id + 1000, default)).Should().BeNull("no PoC, no subject");
    }

    // 2026-12-20-7534j: a PocId seed resolves its PoC's Previews row, created when missing, and the subject carries its id.
    [Fact]
    public async Task PocIdSeed_ResolvesPocRow()
    {
        long id;
        await using (var db = Db()) id = (await PocRows.AddAsync(db, PocRows.Poc("seed-app", "poc-ann"))).Id;

        var (subject, target, refusal) = await new PocPreviewRun(Store(), PreviewRig.Config())
            .ResolveAsync(new PocSeeds(id, null, "ann", false, null, []), default);

        refusal.Should().BeNull();
        target.Should().NotBeNull();
        await using var read = Db();
        var row = await read.Set<AgentSmith.Infrastructure.Persistence.Entities.Preview>().AsNoTracking().SingleAsync(p => p.PocId == id);
        (subject!.Id, subject.PocId, subject.IsBranch, subject.SecretScope).Should().Be((new PreviewId(row.Id), (long?)id, false, SecretScope.PocPreview(id)));
    }

    // 2026-12-20-7534j: a ticket branch preview keeps its token and key in its own scope and reads no PoC's values.
    [Fact]
    public async Task Secrets_Branch_OwnScope_NoPocValues()
    {
        var vault = new Mock<ISecretVault>();
        var values = new Mock<IPocVariableValues>(MockBehavior.Strict);
        values.Setup(v => v.ReadPreviewAsync(new PreviewId(71), It.IsAny<CancellationToken>())).ReturnsAsync(PocVariableValues.None);

        var (written, refused) = await Secrets(vault, values.Object).EnsureAsync(PreviewRig.Branch(), PocsConfigTests.Sound().Targets[0], "run-1", default);

        refused.Should().BeNull();
        written!.Keys.Should().BeEquivalentTo([PocPreviewSecretNames.SyncToken, PocPreviewSecretNames.ViewKey]);
        vault.Verify(v => v.SetAsync(SecretScope.Preview(71), It.IsAny<string>(), It.IsAny<SecretInput>(), PocPreviewSecrets.Actor,
            It.IsAny<CancellationToken>()), Times.Exactly(2));
        vault.Verify(v => v.SetAsync(It.Is<SecretScope>(s => s != SecretScope.Preview(71)), It.IsAny<string>(), It.IsAny<SecretInput>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        values.Verify(v => v.ReadPreviewAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private DbPocPreviewStore Store()
    {
        var services = new ServiceCollection().AddScoped(_ => Db())
            .AddScoped(sp => new PocPreviewRepository(sp.GetRequiredService<AgentSmithDbContext>(), sp.GetRequiredService<PocPreviewSlotRepository>(),
                sp.GetRequiredService<PocPreviewRowRepository>(), TimeProvider.System))
            .AddScoped(sp => new PocPreviewRowRepository(sp.GetRequiredService<AgentSmithDbContext>(), NullLogger<PocPreviewRowRepository>.Instance))
            .AddScoped<PocPreviewSlotRepository>(sp => new PocPreviewSlotRepository(sp.GetRequiredService<AgentSmithDbContext>()))
            .AddScoped(sp => new PreviewPlaceRepository(sp.GetRequiredService<AgentSmithDbContext>()))
            .AddScoped(sp =>
            {
                var db = sp.GetRequiredService<AgentSmithDbContext>();
                var runs = new InitRunRepository(db, TimeProvider.System);
                return new PocPreviewGateRepository(db, runs, new PocRunGateRepository(db, runs, TimeProvider.System),
                    sp.GetRequiredService<PocPreviewSlotRepository>(), sp.GetRequiredService<PocPreviewRowRepository>(), TimeProvider.System);
            })
            .BuildServiceProvider();
        return new DbPocPreviewStore(services.GetRequiredService<IServiceScopeFactory>());
    }

    private static PocPreviewSecrets Secrets(Mock<ISecretVault> vault, PocVariableValues held) =>
        Secrets(vault, Mock.Of<IPocVariableValues>(v => v.ReadPreviewAsync(7, It.IsAny<CancellationToken>()) == Task.FromResult(held)));

    private static PocPreviewSecrets Secrets(Mock<ISecretVault> vault, IPocVariableValues values)
    {
        var provisioning = new PocDatabaseProvisioning(new PocDatabaseAdmin([], Mock.Of<ISecretValues>()), new PocDatabasePasswordMint(),
            NullLogger<PocDatabaseProvisioning>.Instance);
        return new PocPreviewSecrets(values, new SecretWrite(vault.Object, Mock.Of<IConfigStore>(s => s.GetSecrets() == new List<SecretEntity>())), provisioning);
    }

    private static HttpPocPreviewSyncTransport Transport(HttpMessageHandler handler) =>
        new(Mock.Of<IHttpClientFactory>(f => f.CreateClient(HttpPocPreviewSyncTransport.ClientName) == new HttpClient(handler)),
            NullLogger<HttpPocPreviewSyncTransport>.Instance);

    private AgentSmithDbContext Db() =>
        new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite($"Data Source={_path};Default Timeout=30").Options);

    private sealed class AnsweringHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Auth, string? Type)> Seen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add((request.Headers.Authorization!.ToString(), request.Content?.Headers.ContentType?.MediaType));
            return Task.FromResult(answer(request));
        }
    }
}
