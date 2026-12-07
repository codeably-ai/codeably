using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Access;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatIdentity;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: the chat link services over a migrated in-memory SQLite, with the master key, the authority and
/// the dashboard address STATED per case, and every chat reply recorded.
/// </summary>
internal sealed class ChatLinkRig : IDisposable
{
    private readonly ServiceProvider _provider;

    public ChatLinkRig()
    {
        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => MigratedStoreTemplate.Context(Connection));
        services.AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>();
        services.AddScoped<PersonalTokenRepository>().AddScoped<ChatIdentityLinkRepository>()
            .AddScoped<ChatLinkCodeRepository>().AddScoped<ChatLinkNoticeRepository>()
            .AddScoped<ChatThreadLinkRepository>().AddScoped<SpecDialogSessionRepository>() // 2026-12-06-d153b
            .AddScoped<FrontDeskThreadRepository>(); // 2026-12-06-d153d
        _provider = services.BuildServiceProvider();
        Adapter.SetupGet(a => a.Platform).Returns("slack");
        Adapter.Setup(a => a.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string channel, string text, CancellationToken _) => Sent.Add((channel, text)))
            .Returns(Task.CompletedTask);
    }

    /// <summary>2026-12-06-d153b: the store, for a test that reads the conversations beside the links.</summary>
    public SqliteConnection Connection { get; } = MigratedStoreTemplate.OpenCopy();

    public SettableClock Clock { get; } = new();
    public TokenAuthorityConfig Auth { get; } = new() { Authority = "https://login.example/realm", NameClaim = "sub" };
    public AgentSmithConfig Config { get; } = new() { Dialogue = new DialogueGlobalConfig { DashboardUrl = "https://codeably.example/" } };
    public string? Key { get; set; } = NewKey();
    public string? PreviousKey { get; set; }
    public Mock<IPlatformAdapter> Adapter { get; } = new();
    public List<(string Channel, string Text)> Sent { get; } = [];

    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public IServiceScopeFactory Scopes => _provider.GetRequiredService<IServiceScopeFactory>();

    public EfPersonalTokenStore Store() => new(Scopes, new PersonalTokenHasher(new MasterKeyRing(name => name switch
    {
        MasterKeyRing.Variable => Key,
        MasterKeyRing.Variable + "_PREVIOUS" => PreviousKey,
        _ => null,
    })));

    public RoleMappingSource Source() => new(new StoredMappingStub(null), Auth);

    public ChatLinkAvailability Availability()
    {
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(Config);
        return new ChatLinkAvailability(Auth, Store(), loader.Object, new ServerContext("codeably.yml"));
    }

    public ChatPrincipals Principals() =>
        new(Availability(), Scopes, Store(), new PersonalTokenPrincipal(Auth, Source()), Clock);

    public ChatLinkCodes Codes() => new(Scopes, new ChatLinkCodeMint(), Availability(), Clock);

    public ChatLinkOffer Offer() => new(Availability(), Principals(), Codes(), new ChatLinkReplies(), Scopes,
        new PlatformAdapters([Adapter.Object], NullLogger<PlatformAdapters>.Instance), Clock, NullLogger<ChatLinkOffer>.Instance);

    public ChatLinkConfirmation Confirmation()
    {
        var store = Store();
        var own = new OwnPersonalTokens(Auth, store, Clock);
        return new ChatLinkConfirmation(own, store, new PersonalTokenIssuer(store, Source(), own, Clock), Source(),
            Codes(), new ChatLinkStore(Scopes, store, Clock), new ChatLinkReplies());
    }

    /// <summary>A signed-in person holding the operator role.</summary>
    public ClaimsPrincipal Person(string subject) =>
        ResolverUnderTest.Caller(Auth, ("sub", subject), ("roles", BuiltInRoles.Operator));

    /// <summary>The code in the last link sent, or null when none was.</summary>
    public string? LastCode() => Sent.Select(s => Regex.Match(s.Text, @"link=(\S+)")).LastOrDefault(m => m.Success) is { } m
        ? Uri.UnescapeDataString(m.Groups[1].Value) : null;

    /// <summary>Links the Slack user to the person through a direct message and the confirmation; the token's id.</summary>
    public async Task<string> LinkAsync(string chatUserId, string subject)
    {
        await Offer().OfferInDirectMessageAsync(new ChatAccount("slack", chatUserId), "D1", CancellationToken.None);
        var answer = await Confirmation().ConfirmAsync(Person(subject), LastCode()!, subject, CancellationToken.None);
        return answer.Link?.TokenId ?? throw new InvalidOperationException($"{answer.Status}: {answer.Error}");
    }

    public void Dispose()
    {
        _provider.Dispose();
        Connection.Dispose();
    }
}
