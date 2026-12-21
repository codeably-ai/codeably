using System.Security.Cryptography;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Infrastructure.Services.Delegated;
using AgentSmith.Server.Services.Connections.Delegated;
using AgentSmith.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>
/// 2026-12-20-7534d: delegated grants over a migrated SQLite copy with one master key, an Entra authority whose audience is
/// the connection's client, Entra's token endpoint stubbed (<see cref="Entra"/>) and a settable clock — the grant store,
/// the tokens, the writers and the consent check as the server composes them.
/// </summary>
internal sealed class DelegatedRig : IDisposable
{
    public const string ClientSecretName = "MAIL_CLIENT_SECRET";
    public const string ClientSecret = "client-secret-value-1";

    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly ServiceProvider _services;
    private DelegatedTokens? _tokens;

    public DelegatedRig()
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        Keys = new MasterKeyRing(name => name == MasterKeyRing.Variable ? key : null);
        _services = new ServiceCollection()
            .AddScoped(_ => MigratedStoreTemplate.Context(_connection))
            .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AgentSmithDbContext>())
            .AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>()
            .AddScoped<DelegatedGrantRepository>().AddScoped<DelegatedConsentRepository>()
            .AddScoped<ISecretVault>(sp => new StoredSecretRepository(sp.GetRequiredService<AgentSmithDbContext>(), Keys, new SecretEnvelope(), TimeProvider.System))
            .BuildServiceProvider();
        SecretValues.Setup(s => s.Resolve(ClientSecretName)).Returns(ClientSecret);
        Catalog.Setup(s => s.GetMcpServers()).Returns(() => [Mail]);
    }

    public MasterKeyRing Keys { get; }

    public StubHttp Entra { get; } = new();

    public SettableClock Clock { get; } = new() { Now = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero) };

    public Mock<ISecretValues> SecretValues { get; } = new();

    public Mock<IConfigStore> Catalog { get; } = new();

    public TokenAuthorityConfig Auth { get; set; } = new() { Authority = "https://login.microsoftonline.com/tenant-1/v2.0", Audience = "client-1" };

    public McpServerEntity Mail { get; set; } = MailConnection();

    public AgentSmithDbContext Db() => _services.CreateScope().ServiceProvider.GetRequiredService<AgentSmithDbContext>();

    public IServiceScopeFactory Scopes => _services.GetRequiredService<IServiceScopeFactory>();

    public DelegatedGrantStore Store() => new(Scopes);

    public DelegatedSecretValues Secrets() => new(Scopes, Keys, new SecretEnvelope(), NullLogger<DelegatedSecretValues>.Instance);

    public DbDelegatedAccess Access() => new(Scopes);

    public DelegatedEntraClients Clients() => new(new DelegatedConnectionCheck(Auth), SecretValues.Object);

    public EntraDelegatedTokens EntraClient() => new(new HttpClient(Entra), NullLogger<EntraDelegatedTokens>.Instance);

    public DelegatedTokens Tokens() => _tokens ??= new(Store(), Secrets(), Clients(), EntraClient(), Clock, NullLogger<DelegatedTokens>.Instance);

    public DelegatedGrantWriter Writer() =>
        new(Store(), Clients(), EntraClient(), Tokens(), Catalog.Object, Clock, NullLogger<DelegatedGrantWriter>.Instance);

    public DelegatedConsentWriter Consents(IAssignedConnections assigned, IDataLayer? layer = null) =>
        new(Store(), Writer(), assigned, Catalog.Object, layer ?? AnsweringLayer(), Clock, NullLogger<DelegatedConsentWriter>.Instance);

    /// <summary>2026-12-21-09b1b: a data layer whose every read answers, so Allow's first read finds the mailbox readable.</summary>
    private static IDataLayer AnsweringLayer()
    {
        var layer = new Mock<IDataLayer>();
        layer.Setup(l => l.QueryAsync(It.IsAny<string>(), It.IsAny<DataQuery>(), It.IsAny<DataCaller>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DataAnswer<DataRows>(new DataRows([], [], false)));
        return layer.Object;
    }

    /// <summary>A live grant of <paramref name="principal"/> over the mail connection holding <paramref name="refreshToken"/>.</summary>
    public async Task<long> GrantAsync(string principal, string refreshToken = "refresh-token-1") =>
        (await Store().LiveAsync(principal, Mail.Id, "Mail.Read.Shared offline_access", Clock.Now.UtcTicks, new SecretInput(refreshToken), default)).Id!.Value;

    public static McpServerEntity MailConnection(string? mailbox = "shared@example.test") => new(
        "mailbox", string.Empty, null, ClientSecretName, ConnectionTypes.Mail, ConnectionModes.Delegated, null, null, ["builder"],
        "the support mailbox", null, null, MailForm.SliceOf(["Inbox"]), null, "client-1", mailbox, ["Inbox"]);

    public static string TokenAnswer(string access, string? refresh, int expiresIn = 3600) =>
        $"{{\"access_token\":\"{access}\",\"expires_in\":{expiresIn},\"scope\":\"Mail.Read.Shared\""
        + (refresh is null ? string.Empty : $",\"refresh_token\":\"{refresh}\"") + "}";

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }
}
