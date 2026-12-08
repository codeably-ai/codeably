using System.Security.Claims;
using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatIdentity;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.FrontDesk;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.Server.ChatIdentity;
using AgentSmith.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the chat thread window over d153a's link store — Slack and Teams record what they are shown, the
/// operator tools record who called them, and the conversations are dashboard sessions in the same store.
/// </summary>
internal sealed class ChatThreadRig : IDisposable
{
    private readonly ChatLinkRig _store = new();

    public ChatThreadRig()
    {
        _store.Config.Projects["shop"] = new ResolvedProject { Name = "shop" };
        Context = MigratedStoreTemplate.Context(_store.Connection);
        Principals.Setup(p => p.OfAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string user, CancellationToken _) => Linked.TryGetValue(user, out var person)
                ? new ChatPrincipal(ChatLinkState.Linked, person) : ChatPrincipal.Unlinked);
        Offer.Setup(o => o.ForChannelAsync(It.IsAny<ChatAccount>(), It.IsAny<CancellationToken>())).ReturnsAsync(LinkLine);
    }

    public const string LinkLine = "Send me a direct message to link your account.";

    public AgentSmithDbContext Context { get; }
    public RecordingThreadAdapter Slack { get; } = new("slack");
    public RecordingThreadAdapter Teams { get; } = new("teams", "https://smba.example/");
    public RecordingChatToolCalls Tools { get; } = new();
    public Dictionary<string, ClaimsPrincipal> Linked { get; } = [];
    public Mock<IChatPrincipals> Principals { get; } = new();
    public Mock<IChatLinkOffer> Offer { get; } = new();
    public string? DashboardUrl { set => _store.Config.Dialogue.DashboardUrl = value; }

    /// <summary>Links a chat user to a signed-in person holding the operator role.</summary>
    public ClaimsPrincipal Link(string chatUserId, string subject) => Linked[chatUserId] = _store.Person(subject);

    public ChatConversationAddress Address() => new(_store.Availability());
    public ChatThreadAdapters Threads => new([Slack, Teams], NullLogger<ChatThreadAdapters>.Instance);
    public ChatThreadLinks Links() => new(_store.Scopes);
    public ChatThreadMirror Mirror() => new(Links(), Threads, new ChatThreadReplies(), Address(), new ChatLinkReplies(),
        NullLogger<ChatThreadMirror>.Instance, Busy());

    /// <summary>2026-12-08-c513a: the busy marks every replica shares.</summary>
    public InMemoryChatBusyMarks BusyMarks { get; } = new();

    public ChatBusy Busy() => new(BusyMarks, Threads, TimeProvider.System, NullLogger<ChatBusy>.Instance);
    public ChatThreadCards Cards() => new(Links(), Mirror(), Threads, new SpecDialogOutcomeComposer(), Address(),
        NullLogger<ChatThreadCards>.Instance);

    public ChatThreadWindow Window() => new(new SpecCommandParser(), Opener(),
        new ChatThreadInbound(new ChatConversationCalls(Tools), Person(), Links(), Mirror(), Threads, new ChatThreadReplies(), Busy()), Links(),
        Ending());

    /// <summary>2026-12-08-8126b: the end of what a thread shows, over this rig's links and access.</summary>
    public ChatConversationEnding Ending() => new(Person(), Links(), Threads, new ChatThreadReplies(),
        new SpecDialogOwnership(new SpecDialogSessionRepository(Context)), ProjectScopeUnderTest.Scope(Access(), Context),
        Questions);

    /// <summary>2026-12-08-8126b: the questions conversations wait on, as this process holds them.</summary>
    public SpecDialogPendingQuestions Questions { get; } = new(new SpecDialogTurnGate(TimeProvider.System));

    public ChatThreadPerson Person() =>
        new(Principals.Object, Offer.Object, _store.Availability(), Threads, new ChatThreadReplies());

    public ChatConversationOpener Opener() => new(new ChatConversationCalls(Tools), Person(), Links(),
        new SpecDialogScopeResolver(Loader()), new SpecDialogReplyComposer(), Threads, new ChatThreadReplies(), _store.Clock,
        Access(),
        new ChatTicketCheck(Loader(), new TicketConversationBinder(TicketProviders(), new SpecDialogSessionRepository(Context),
            NullLogger<TicketConversationBinder>.Instance), Access()), Busy());

    /// <summary>2026-12-07-a771a: whether this installation enforces permissions; off by default, as before.</summary>
    public bool Enforcing { get; set; }

    public ProjectAccess Access()
    {
        var auth = Auth();
        return ProjectScopeUnderTest.Access(auth, ResolverUnderTest.With(auth), "shop");
    }

    private TokenAuthorityConfig Auth() => new() { Authority = _store.Auth.Authority, NameClaim = "sub", Enforce = Enforcing };

    /// <summary>2026-12-07-a771a: links a chat user to a personal token of <paramref name="scope"/> whose owner holds
    /// <paramref name="role"/> — the principal chat acts as, narrowed to its scope.</summary>
    public ClaimsPrincipal LinkToken(string chatUserId, string subject, string role, string scope) =>
        Linked[chatUserId] = new PersonalTokenPrincipal(_store.Auth, _store.Source()).Build(new PersonalTokenRecord(
            Guid.NewGuid().ToString("N")[..16], subject, subject, "Slack", scope, [role], [], [], DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(1), null, null, null, "k"));

    /// <summary>2026-12-08-db59: how often the tracker was asked for a ticket.</summary>
    public int TicketReads { get; private set; }

    /// <summary>2026-12-08-db59: links a chat user to a person holding only the reader role, so no dialog.write.</summary>
    public ClaimsPrincipal LinkReader(string chatUserId, string subject) => Linked[chatUserId] =
        ResolverUnderTest.Caller(Auth(), ("sub", subject), ("roles", BuiltInRoles.Reader));

    /// <summary>2026-12-08-db59: the tickets shop's tracker returns, by bare id; any other id is not there.</summary>
    public HashSet<string> Tickets { get; } = ["12"];

    private ITicketProviderFactory TicketProviders()
    {
        var provider = new Mock<ITicketProvider>();
        provider.Setup(p => p.GetTicketAsync(It.IsAny<TicketId>(), It.IsAny<CancellationToken>()))
            .Callback(() => TicketReads++)
            .ReturnsAsync((TicketId id, CancellationToken _) => Tickets.Contains(id.Value)
                ? new Ticket(id, $"Ticket {id.Value}", string.Empty, null, "open", "github")
                : throw new InvalidOperationException($"no ticket {id.Value}"));
        var factory = new Mock<ITicketProviderFactory>();
        factory.Setup(f => f.Create(It.IsAny<TrackerConnection>())).Returns(provider.Object);
        return factory.Object;
    }

    /// <summary>2026-12-06-d153d: the installation's configuration, where dialogue.admin_agent is set per case.</summary>
    public AgentSmithConfig Config => _store.Config;

    /// <summary>2026-12-06-d153d: the front-desk rows as one replica sees them.</summary>
    public FrontDeskThreads DeskRows() => new(_store.Scopes, TimeProvider.System);

    /// <summary>2026-12-06-d153d: the chat front desk with its turns run by <paramref name="runs"/>.</summary>
    public FrontDeskTurnRunner FrontDesk(IActRun runs) => new(
        new FrontDeskAdmission(Tools, Person(), Threads, new ChatThreadReplies(), new FrontDeskReplies(), Loader(),
            new ServerContext("codeably.yml")),
        DeskRows(), new FrontDeskTurn(runs, new FrontDeskReplies()), Links(), Window(), Threads, TimeProvider.System,
        NullLogger<FrontDeskTurnRunner>.Instance, Busy());

    /// <summary>The outcome flow and decisions with the thread's card beside the dashboard's.</summary>
    public SpecDialogDecisionHarness Harness(IOutcomeSink? sink = null) => new(Context,
        channel: new DashboardOutcomeChannel(new SpecDialogProposalComposer(new EpicChildOrderer(), new BugTicketRenderer()),
            NullLogger<DashboardOutcomeChannel>.Instance, cards: Cards()),
        sink: sink, threadCards: Cards());

    /// <summary>A dashboard conversation open under <paramref name="dialogId"/>, as the first message opens it.</summary>
    public Task<ConversationState> OpenDashboardAsync(string dialogId) =>
        Harness().OpenAsync(DispatcherDefaults.PlatformDashboard, dialogId);

    /// <summary>Sends <c>/spec shop</c> in a Slack thread as <paramref name="user"/>; the link's minted dialog id.</summary>
    public async Task<string> LinkThreadAsync(string user = "U1", string thread = "T1", string platform = "slack")
    {
        await Window().TryMessageAsync(new ChatThreadMessage(platform, "C1", thread, user, "/spec shop"), CancellationToken.None);
        return (await Links().ForThreadAsync(platform, thread, CancellationToken.None))!.DialogId;
    }

    public RecordingThreadAdapter Adapter(string platform) => platform == "teams" ? Teams : Slack;

    private IConfigurationLoader Loader()
    {
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(_store.Config);
        return loader.Object;
    }

    public void Dispose()
    {
        Context.Dispose();
        _store.Dispose();
    }
}
