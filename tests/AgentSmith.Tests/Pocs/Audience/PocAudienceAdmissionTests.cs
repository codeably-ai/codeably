using System.Net;
using System.Text.Json;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Server.Services.Pocs.Audience;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e, on an enforcing server: a named PoC admits its makers and the people it lists — a sub, or a typed email
/// matched once case-insensitively and then pinned to the sub that matched it; nobody else. With a technical connection,
/// nobody but its makers is admitted until the privacy notice is confirmed, and a slice widened since stops them at once.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocAudienceAdmissionTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task PocAudienceAdmission_UnlistedNamed_Refused()
    {
        var poc = await SeedAsync("au-unlisted");

        (await AskAsync(poc, "bob-person", "bob@example.com")).Should().Contain("not one of them");
        (await AskAsync(poc, "ann-person", null)).Should().BeNull("a maker is always admitted");
    }

    [Fact]
    public async Task PocAudienceAdmission_ListedSub_GetsACodeThroughTheSignInRoute()
    {
        var poc = await SeedAsync("au-listed");
        var refused = await CodeAsync(Bob, poc.Id);
        await _client.ReadAsync(db => AddViewerAsync(db, new PocViewer { PocId = poc.Id, Principal = "bob-person", Name = "Bob" }));

        var admitted = await CodeAsync(Bob, poc.Id);

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        admitted.StatusCode.Should().Be(HttpStatusCode.OK, await admitted.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PocAudienceAdmission_EmailCaseDiffers_Admitted_AndPinsTheSub()
    {
        var poc = await SeedAsync("au-email");
        var added = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/audience/viewers", new { email = "Bob.Smith@Example.com" });
        added.StatusCode.Should().Be(HttpStatusCode.OK, await added.Content.ReadAsStringAsync());

        (await AskAsync(poc, "bob-person", "BOB.SMITH@example.COM")).Should().BeNull();

        var row = await _client.ReadAsync(db => db.Set<PocViewer>().AsNoTracking().SingleAsync(v => v.PocId == poc.Id));
        row.Principal.Should().Be("bob-person");
    }

    [Fact]
    public async Task PocAudienceAdmission_PinnedSubDiffers_Refused()
    {
        var poc = await SeedAsync("au-pinned");
        await _client.ReadAsync(db => AddViewerAsync(db, new PocViewer { PocId = poc.Id, Email = "bob@example.com", Name = "bob@example.com" }));
        (await AskAsync(poc, "bob-person", "bob@example.com")).Should().BeNull();

        (await AskAsync(poc, "eve-person", "Bob@Example.com")).Should().Contain("not one of them", "the email matched once; the sub alone matches after");
    }

    [Fact]
    public async Task PocAudienceAdmission_SliceWidened_Refused()
    {
        var poc = await SeedAsync("au-slice");
        await _client.ReadAsync(db => AddViewerAsync(db, new PocViewer { PocId = poc.Id, Principal = "bob-person", Name = "Bob" }));
        var frames = new PocAudienceGateTests.Frames([new PocConnectionFrame("sales-db", 5, null, "orders: region=EU")]);
        var admission = new PocAudienceAdmission(new FramedScopes(fixture.Server.Services.GetRequiredService<IServiceScopeFactory>(), frames));
        var viewer = new PocSignInViewer(poc.Id, "bob-person", "Bob", null);

        var unconfirmed = await admission.RefusalAsync(viewer, default);
        await ConfirmAsync(poc.Id, frames.Current);
        var confirmed = await admission.RefusalAsync(viewer, default);
        frames.Current = [new PocConnectionFrame("sales-db", 5, null, "orders: all regions")];
        var widened = await admission.RefusalAsync(viewer, default);

        unconfirmed.Should().Contain("until they confirm who may see the data", "a viewer is refused without the confirmed notice");
        confirmed.Should().BeNull();
        widened.Should().Contain("until they confirm").And.NotContain("sales-db", "the refused person learns nothing of the PoC's data");
        (await admission.RefusalAsync(viewer with { Principal = "ann-person" }, default)).Should().BeNull("its makers are always in");
    }

    [Fact]
    public async Task PocAudienceAdmission_PublicWithATechnicalConnection_Refused()
    {
        var poc = await SeedAsync("au-public");
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.SignInMode, PocSignInModes.Public)));
        var frames = new PocAudienceGateTests.Frames([new PocConnectionFrame("sales-db", 5, null, "orders")]);
        var admission = new PocAudienceAdmission(new FramedScopes(fixture.Server.Services.GetRequiredService<IServiceScopeFactory>(), frames));
        var anyone = new PocSignInViewer(poc.Id, "eve-person", "Eve", null);

        (await admission.RefusalAsync(anyone, default)).Should().NotBeNull("a technical connection's frame never allows a public PoC");
        frames.Current = [];
        (await admission.RefusalAsync(anyone, default)).Should().BeNull();
    }

    private async Task ConfirmAsync(long pocId, IReadOnlyList<PocConnectionFrame> frames)
    {
        var audience = (await fixture.Server.Services.GetRequiredService<IPocAudienceStore>().ReadAsync(pocId, default))!;
        var json = JsonSerializer.Serialize(PocPrivacyFingerprint.Confirm(audience, frames, "Ann", 1));
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrivacyConfirmation, json)));
    }

    private Task<string?> AskAsync(Poc poc, string principal, string? email) =>
        fixture.Server.Services.GetRequiredService<IPocSignInAdmission>().RefusalAsync(new PocSignInViewer(poc.Id, principal, principal, email), default);

    private Task<HttpResponseMessage> CodeAsync(string group, long pocId) => _client.CallAsync(group, HttpMethod.Post, "/api/poc-sign-in/code",
        new Dictionary<string, object> { ["poc"] = pocId, ["state"] = "state-from-the-guard-0001", ["return"] = "/" });

    internal static async Task<int> AddViewerAsync(AgentSmith.Infrastructure.Persistence.AgentSmithDbContext db, PocViewer viewer)
    {
        viewer.AddedBy = "Ann";
        db.Add(viewer);
        return await db.SaveChangesAsync();
    }

    private Task<Poc> SeedAsync(string name) => _client.ReadAsync(db => PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann")));

    // The admission asks its scope for the PoC's frames; these scopes answer with the test's frames and everything else as the server.
    private sealed class FramedScopes(IServiceScopeFactory inner, IPocConnectionFrames frames) : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => new Scope(inner.CreateScope(), frames);

        private sealed class Scope(IServiceScope inner, IPocConnectionFrames frames) : IServiceScope, IServiceProvider
        {
            public IServiceProvider ServiceProvider => this;
            public object? GetService(Type serviceType) =>
                serviceType == typeof(IPocConnectionFrames) ? frames : inner.ServiceProvider.GetService(serviceType);
            public void Dispose() => inner.Dispose();
        }
    }
}
