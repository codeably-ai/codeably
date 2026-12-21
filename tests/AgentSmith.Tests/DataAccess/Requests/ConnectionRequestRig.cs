using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Services.Connections.Requests;
using AgentSmith.Server.Services.Pocs.SignIn;
using AgentSmith.Server.Services.Tickets;
using AgentSmith.Tests.DataAccess.Delegated;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>
/// 2026-12-21-09b1b: mailbox access requests over a migrated SQLite copy — one live PoC holding the delegated mail connection
/// 'mailbox', a settable admission, the access log the refusal is read from, the filing and the inbox as the server builds them.
/// </summary>
internal sealed class ConnectionRequestRig : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly ServiceProvider _services;

    public ConnectionRequestRig()
    {
        _services = new ServiceCollection()
            .AddScoped(_ => MigratedStoreTemplate.Context(_connection))
            .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AgentSmithDbContext>())
            .AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>()
            .AddScoped<PocRepository>().AddScoped<ConnectionAccessRequestRepository>()
            .AddScoped<DataAccessLogReader>().AddScoped<DataAccessEntryRepository>()
            .BuildServiceProvider();
        Store.Setup(s => s.GetMcpServers()).Returns(() => [Mail]);
        Assigned.Setup(a => a.ForPocAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => [Mail.Id]);
        Admission.Setup(a => a.RefusalAsync(It.IsAny<PocSignInViewer>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        using var scope = _services.CreateScope();
        PocId = PocRows.AddAsync(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>(), PocRows.Poc("orders", "alpha")).GetAwaiter().GetResult().Id;
    }

    public long PocId { get; }

    public McpServerEntity Mail { get; set; } = DelegatedRig.MailConnection() with { Folders = ["Inbox", "Orders"] };

    public Mock<IConfigStore> Store { get; } = new();

    public Mock<IAssignedConnections> Assigned { get; } = new();

    public Mock<IPocSignInAdmission> Admission { get; } = new();

    public static ClaimsPrincipal Person(string sub = "ann-sub", string email = "ann@example.test") =>
        new(new ClaimsIdentity([new Claim("sub", sub), new Claim("email", email)], "test"));

    public ConnectionRequestFiling Filing(IServiceScope scope) => new(Store.Object, Assigned.Object,
        scope.ServiceProvider.GetRequiredService<PocRepository>(), Admission.Object,
        new PocSignInPerson(new TokenAuthorityConfig(), new TicketProjects(Loader(), new ServerContext("unused"))),
        new MailboxRefusals(scope.ServiceProvider.GetRequiredService<DataAccessLogReader>()), new ConnectionRequestSteps(),
        scope.ServiceProvider.GetRequiredService<ConnectionAccessRequestRepository>(), TimeProvider.System);

    public ConnectionRequestInbox Inbox(IServiceScope scope) =>
        new(scope.ServiceProvider.GetRequiredService<ConnectionAccessRequestRepository>(), TimeProvider.System);

    public IServiceScope Scope() => _services.CreateScope();

    /// <summary>The person's latest read of the connection, as the data layer logs it.</summary>
    public async Task ReadAsync(string principal, string? refusal, string? code = AgentSmith.Infrastructure.Services.Delegated.GraphMailRefusals.MailboxAccessDenied)
    {
        using var scope = Scope();
        await scope.ServiceProvider.GetRequiredService<DataAccessEntryRepository>().AddAsync(new DataAccessRecord(
            DateTimeOffset.UtcNow, Mail.Id, null, DataCaller.App(PocId, principal, "Ann"), DataAccessWords.Query, null, refusal is null ? 1 : null,
            refusal is null ? DataAccessWords.Answered : DataAccessWords.Refused, refusal, 5, refusal is null ? null : code), default);
    }

    public const string Denied = "Connection 'mailbox': Graph answered 403 (ErrorAccessDenied).";

    private static IConfigurationLoader Loader()
    {
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(new AgentSmithConfig
        {
            Pocs = new PocsConfig { Audience = new PocAudienceConfig { EmailClaim = "email" } },
        });
        return loader.Object;
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }
}
