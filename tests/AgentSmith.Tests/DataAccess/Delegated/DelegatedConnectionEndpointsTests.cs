using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d, on an enforcing SQLite-backed server: Your connections acts on the caller's own grants only —
/// another person's grant is 404 and stays; revoking one's own deletes its consents; the list holds no one else's.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class DelegatedConnectionEndpointsTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task DelegatedConnectionEndpoints_OthersGrant_404()
    {
        var bobs = await SeedGrantAsync("bob-person", "mail-others");

        var answer = await _client.CallAsync(Ann, HttpMethod.Delete, $"/api/identity/connections/grants/{bobs}");

        answer.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.ReadAsync(db => db.Set<DelegatedGrant>().CountAsync(g => g.Id == bobs))).Should().Be(1);
    }

    [Fact]
    public async Task DelegatedConnectionEndpoints_Revoke_RemovesConsents()
    {
        var mine = await SeedGrantAsync("ann-person", "mail-revoke", consentFor: 41);

        var answer = await _client.CallAsync(Ann, HttpMethod.Delete, $"/api/identity/connections/grants/{mine}");

        answer.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.ReadAsync(db => db.Set<DelegatedConsent>().CountAsync(c => c.Connection == "mail-revoke"))).Should().Be(0);
        (await _client.ReadAsync(db => db.Set<DelegatedGrant>().CountAsync(g => g.Id == mine))).Should().Be(0);
    }

    [Fact]
    public async Task DelegatedConnectionEndpoints_List_HoldsOnlyOwnGrants()
    {
        await SeedGrantAsync("ann-person", "mail-list-ann");
        await SeedGrantAsync("bob-person", "mail-list-bob");

        var answer = await _client.CallAsync(Ann, HttpMethod.Get, "/api/identity/connections");

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        var connections = (await answer.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Select(g => g.GetProperty("connection").GetString()).ToList();
        connections.Should().Contain("mail-list-ann").And.NotContain("mail-list-bob");
    }

    [Fact]
    public async Task DelegatedConnectionEndpoints_WithdrawOthersConsent_404()
    {
        await SeedGrantAsync("bob-person", "mail-withdraw", consentFor: 42);

        var answer = await _client.CallAsync(Ann, HttpMethod.Delete, "/api/identity/connections/mail-withdraw/consents/42");

        answer.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.ReadAsync(db => db.Set<DelegatedConsent>().CountAsync(c => c.Connection == "mail-withdraw"))).Should().Be(1);
    }

    private Task<long> SeedGrantAsync(string principal, string connection, long? consentFor = null) => _client.ReadAsync(async db =>
    {
        var grant = new DelegatedGrant { Principal = principal, Connection = connection, Scopes = "Mail.Read.Shared", GrantedAtTicks = 1 };
        db.Add(grant);
        if (consentFor is { } poc) db.Add(new DelegatedConsent { Principal = principal, Connection = connection, PocId = poc, AtTicks = 1 });
        await db.SaveChangesAsync();
        return grant.Id;
    });
}
