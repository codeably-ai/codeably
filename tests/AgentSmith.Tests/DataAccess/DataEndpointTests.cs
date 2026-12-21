using System.Net;
using System.Net.Http.Json;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.DataAccess;

/// <summary>
/// 2026-12-20-7534c, over HTTP on an enforcing server: an app's data call is answered for the person its guard signed, and
/// for nobody else — no token or a token another key signed is 401; a viewer the makers removed, and every caller of a
/// public PoC, is 403 at once; an admitted person reaches the data layer, which then decides on the connection.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class DataEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task DataEndpoints_NoTokenOrForeignKey_Returns401()
    {
        var poc = await SeedAsync("data-401");
        await GuardKeyAsync(poc.Id);

        var none = await TablesAsync(poc.Id, null);
        var forged = await TablesAsync(poc.Id, Sign("not-this-pocs-key", poc.Id, "ann-person"));

        none.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        forged.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DataEndpoints_Maker_ReachesTheDataLayer()
    {
        var poc = await SeedAsync("data-maker");
        var key = await GuardKeyAsync(poc.Id);

        var answer = await TablesAsync(poc.Id, Sign(key, poc.Id, "ann-person"));

        answer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).Should().Contain("not in the catalog", "the person passed; the connection decides");
    }

    [Fact]
    public async Task DataEndpoints_ViewerNoLongerAdmitted_Returns403()
    {
        var poc = await SeedAsync("data-viewer");
        var key = await GuardKeyAsync(poc.Id);
        var viewer = await _client.ReadAsync(db => AddViewerAsync(db, poc.Id));
        var admitted = await TablesAsync(poc.Id, Sign(key, poc.Id, "bob-person"));

        await _client.ReadAsync(db => db.Set<PocViewer>().Where(v => v.Id == viewer.Id).ExecuteDeleteAsync());
        var removed = await TablesAsync(poc.Id, Sign(key, poc.Id, "bob-person"));

        (await admitted.Content.ReadAsStringAsync()).Should().Contain("not in the catalog");
        removed.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await removed.Content.ReadAsStringAsync()).Should().Contain("makers name");
    }

    [Fact]
    public async Task DataEndpoints_PublicModePoc_Returns403()
    {
        var poc = await SeedAsync("data-public");
        var key = await GuardKeyAsync(poc.Id);
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.SignInMode, PocSignInModes.Public)));

        var tables = await TablesAsync(poc.Id, Sign(key, poc.Id, "ann-person"));
        var query = await SendAsync(HttpMethod.Post, "/api/data/shop/query", Sign(key, poc.Id, "ann-person"), new { table = "orders" });

        tables.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await tables.Content.ReadAsStringAsync()).Should().Contain("public PoC");
        query.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static async Task<PocViewer> AddViewerAsync(AgentSmith.Infrastructure.Persistence.AgentSmithDbContext db, long pocId)
    {
        var row = new PocViewer { PocId = pocId, Principal = "bob-person", Name = "Bob", AddedBy = "ann" };
        db.Add(row);
        await db.SaveChangesAsync();
        return row;
    }

    private static string Sign(string secret, long pocId, string principal) =>
        new PocViewerTokens(NullLogger<PocViewerTokens>.Instance).Sign(new PocGuardKeys().Derive(secret, PocGuardKeys.ViewerInfo),
            new PocViewerClaims(pocId, principal, principal, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60));

    private Task<HttpResponseMessage> TablesAsync(long pocId, string? token) =>
        SendAsync(HttpMethod.Get, "/api/data/shop/tables", token, null);

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, object? body)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        if (token is not null) request.Headers.Add(PocViewerTokens.Header, token);
        return fixture.Server.Client.SendAsync(request);
    }

    private async Task<string> GuardKeyAsync(long pocId)
    {
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var (key, _, refusal) = await scope.ServiceProvider.GetRequiredService<PocGuardKeyStore>().EnsureAsync(pocId, string.Empty, default);
        key.Should().NotBeNull(refusal);
        return key!;
    }

    private Task<Poc> SeedAsync(string name) => _client.ReadAsync(db => PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann")));
}
