using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Server.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>
/// 2026-12-20-7534b: an enforcing server over a migrated store with PoCs on. ann and bob hold the poc role (which carries
/// connections.assign); operators the operator role; admins the admin role; alpha-assigners connections.assign only
/// through a binding of alpha; configurers config.read and config.write globally and nothing over connections. The
/// configuration names alpha, poc-ann and poc-bob; alpha has a config row.
/// </summary>
public sealed class ConnectionRoutesFixture : AuthorityFixture
{
    public const string Ann = "ann";
    public const string Bob = "bob";
    public const string Operators = "operators";
    public const string Admins = "admins";
    public const string AlphaAssigners = "alpha-assigners";
    public const string Configurers = "configurers";

    protected override bool MigratesStore => true;

    protected override Action<IServiceCollection>? Services => services =>
    {
        services.RemoveAll<IStoredRoleMapping>();
        services.AddSingleton<IStoredRoleMapping>(new StoredMappingStub(Mapping()));
        services.RemoveAll<IConfigurationLoader>();
        services.AddSingleton<IConfigurationLoader>(new ProjectScopeUnderTest.FixedLoader(new AgentSmithConfig
        {
            Projects = new[] { "alpha", "poc-ann", "poc-bob" }.ToDictionary(name => name, name => new ResolvedProject
            {
                Name = name, Repos = [new RepoConnection { Name = "src" }],
            }, StringComparer.OrdinalIgnoreCase),
            Pocs = new PocsConfig
            {
                Enabled = true, ProjectAgent = "claude", ProjectTracker = "issues",
                Targets = [new PocTargetConfig { Name = "main", SourceRepo = "gh/poc-src", DomainPattern = "{app}.poc.example.internal", Registry = PocsConfigTests.SoundRegistry() }],
            },
        }));
    };

    protected override string AuthYaml(string authority) => $"""
        auth:
          authority: {authority}
          audience: {Audience}
          enforce: true
          role_claim: roles
          group_claim: groups
          name_claim: sub
        """;

    public Task<HttpResponseMessage> CallAsync(string group, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", Issuer.Token(Audience, extra: [new Claim("groups", group)], subject: $"{group}-person"));
        return Server.Client.SendAsync(request);
    }

    public async Task<T> ReadAsync<T>(Func<AgentSmithDbContext, Task<T>> read)
    {
        await using var scope = Server.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>());
    }

    public IConfigStore Store => Server.Services.GetRequiredService<IConfigStore>();

    /// <summary>A connection owned by this group's person, written into the catalog once.</summary>
    public void Connection(string name, string ownerGroup)
    {
        if (Store.GetMcpServers().Any(c => c.Id == name)) return;
        Store.UpsertMcpServer(new McpServerEntity(name, "http", "https://mcp.example.internal", null, "database",
            Owner: new ConnectionOwner($"{ownerGroup}-person", ownerGroup)), new ChangeAttribution("test"));
    }

    /// <summary>alpha's config row, written once, then read into the store.</summary>
    public async Task AlphaAsync()
    {
        await ReadAsync(async db =>
        {
            if (await db.Set<ConfigEntity>().AnyAsync(e => e.EntityType == "project" && e.EntityId == "alpha")) return 0;
            db.Add(new ConfigEntity { EntityType = "project", EntityId = "alpha", Doc = "{}", UpdatedBy = "operator" });
            return await db.SaveChangesAsync();
        });
        Store.Load();
    }

    public Task<Poc> PocAsync(string name) => ReadAsync(db => PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann")));

    private static RoleMappingConfig Mapping() => new()
    {
        RoleClaim = "roles", GroupClaim = "groups",
        GroupRoles = new()
        {
            [Admins] = [BuiltInRoles.Admin], [Operators] = [BuiltInRoles.Operator],
            [Ann] = [BuiltInRoles.Poc], [Bob] = [BuiltInRoles.Poc], [Configurers] = ["configurer"],
        },
        Roles = new() { ["assigner"] = [Permissions.ConnectionsAssign], ["configurer"] = [Permissions.ConfigRead, Permissions.ConfigWrite] },
        ProjectBindings = [new() { Project = "alpha", Groups = [AlphaAssigners], Roles = ["assigner"] }],
    };
}
