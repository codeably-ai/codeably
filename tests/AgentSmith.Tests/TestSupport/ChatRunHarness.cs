using AgentSmith.Application.Services.Dialogue;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Server.Services.Dialogue;
using AgentSmith.Application.Services.Filing;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Series;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.TestSupport;

/// <summary>
/// One server process's view of chat-started runs, composed through the production
/// registration over a real migrated SQLite store. Only the edges are doubles: the chat
/// platforms, the live dialogue stream and the hot answer stream. Two harnesses over one
/// connection are two processes — a restart, or a second replica — sharing one database.
/// </summary>
internal sealed class ChatRunHarness : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly SqliteConnection _connection;
    private readonly bool _ownsConnection;

    public ChatRunHarness(SqliteConnection? shared = null)
    {
        _ownsConnection = shared is null;
        _connection = shared ?? MigratedStoreTemplate.OpenCopy();
        _services = Compose().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    public SqliteConnection Connection => _connection;
    public RecordingThreadAdapter Slack { get; } = new("slack");
    public RecordingThreadAdapter Teams { get; } = new("teams", "https://smba.example/emea");
    public StubQuestionReader LiveQuestions { get; } = new();
    public HotStreamRecorder HotStream { get; } = new();
    public SettableClock Clock { get; } = new();
    public AgentSmithConfig Config { get; } = new();

    public T Get<T>() where T : notnull => _services.GetRequiredService<T>();

    /// <summary>2026-12-06-d153e: the series a parked run's ticket may belong to.</summary>
    public AgentSmith.Tests.Series.InMemorySeriesRunStore Series { get; } = new();

    public void SeedRun(string runId, string status, bool finished, string? summary = null, params string[] prUrls) =>
        SeedRunOn(runId, Ticket, status, finished, summary, prUrls);

    /// <summary>2026-12-06-d153e: a run on <paramref name="ticketId"/> of project sample, started now.</summary>
    public void SeedRunOn(string runId, string ticketId, string status, bool finished, string? summary = null, params string[] prUrls)
    {
        using var ctx = MigratedStoreTemplate.Context(_connection);
        ctx.Runs.Add(new Run
        {
            Id = runId, Project = Project, TicketId = ticketId, Pipeline = "code", Status = status, Summary = summary,
            StartedAt = Clock.Now, FinishedAt = finished ? Clock.Now : null,
        });
        foreach (var (url, i) in prUrls.Select((u, i) => (u, i)))
            ctx.RunRepos.Add(new RunRepo { RunId = runId, RepoName = $"repo-{i}", PrUrl = url });
        ctx.SaveChanges();
    }

    public const string Project = "sample";
    public const string Ticket = "42";

    /// <summary>
    /// 2026-12-06-d153e: a thread linked, at the clock's now, to an open dashboard conversation that filed
    /// <paramref name="filedTickets"/> — or, with none, is bound to <paramref name="boundTicket"/>. Returns the session id.
    /// </summary>
    public string LinkThread(ChatThread thread, string[] filedTickets, string? boundTicket = null, bool linked = true)
    {
        using var ctx = MigratedStoreTemplate.Context(_connection);
        var sessionId = $"s-{thread.ThreadId}";
        ctx.Add(new SpecDialogSession
        {
            SessionId = sessionId, Platform = "dashboard", ChannelId = "dashboard", ThreadId = $"d-{thread.ThreadId}",
            UserId = "alice", Project = Project, LastActivityAt = Clock.Now,
            TicketKey = boundTicket is null ? null : $"github-{boundTicket}", Tracker = boundTicket is null ? null : "github",
            LatestFilingJson = filedTickets.Length == 0 ? null : FilingJson(filedTickets),
        });
        if (boundTicket is not null)
            ctx.Add(new SpecDialogTicketText { SessionId = sessionId, TicketId = boundTicket, Title = "bound" });
        if (linked)
            ctx.Add(new ChatThreadLink
            {
                Platform = thread.Platform, ChannelId = thread.ChannelId, ThreadId = thread.ThreadId!, ReplyEndpoint = thread.ReplyEndpoint,
                DialogId = $"d-{thread.ThreadId}", SessionId = sessionId, Project = Project, LinkedBy = thread.RequestedBy,
                LinkedAt = Clock.Now,
            });
        ctx.SaveChanges();
        return sessionId;
    }

    private string FilingJson(string[] tickets) => System.Text.Json.JsonSerializer.Serialize(
        new SpecDialogFiling([.. tickets.Select(t => new FiledTicket($"#{t}", "work") { TicketId = t, Project = Project })], null, Clock.Now),
        new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

    public Task ParkAsync(string runId, DialogQuestion question) =>
        Get<IRunCheckpointStore>().SaveAsync(new RunCheckpointRecord(
            runId, Project, Ticket, "github", "code", runId, question.QuestionId,
            System.Text.Json.JsonSerializer.Serialize(question), "[]", "{}", 1,
            Clock.Now, Clock.Now.AddDays(3), null), CancellationToken.None);

    public void Dispose()
    {
        _services.Dispose();
        if (_ownsConnection) _connection.Dispose();
    }

    private ServiceCollection Compose()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<TimeProvider>(Clock);
        services.AddScoped<IUnitOfWork>(_ => MigratedStoreTemplate.Context(_connection));
        services.AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>();
        services.AddScoped<RunCheckpointRepository>().AddScoped<DialogueAnswerRepository>();
        services.AddSingleton<IRunCheckpointStore, DbRunCheckpointStore>();
        services.AddSingleton<IDialogueAnswerInbox, DbDialogueAnswerInbox>();
        services.AddSingleton<IDialogueTransport>(sp =>
            new DurableDialogueTransport(HotStream, sp.GetRequiredService<IDialogueAnswerInbox>()));
        services.AddSingleton<IChatThreadAdapter>(Slack).AddSingleton<IChatThreadAdapter>(Teams);
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(() => Config);
        services.AddSingleton(loader.Object);
        services.AddSingleton(new ServerContext("agentsmith.yml"));
        // The startup configuration names no dashboard: a link can only come from the live one.
        services.AddSingleton(new RunAnswerLink(new AgentSmithConfig(), DashboardAddressRig.None));
        services.AddSingleton(DashboardAddressRig.None); // 2026-12-21-4b12
        // 2026-12-06-d153e: what the follower binds by — the thread links, their conversations and the series.
        services.AddScoped<ChatThreadLinkRepository>().AddScoped<SpecDialogSessionRepository>()
            .AddScoped<SpecDialogTicketTextRepository>().AddScoped<SpecDialogLatestOutcomeStore>().AddScoped<BoundSessionNudge>()
            .AddSingleton(Mock.Of<ITicketActivityNudge>());
        services.AddSingleton(new SeriesLedRun(Series, Config));
        services.AddChatRunBinding();
        services.AddSingleton<IDialogueQuestionReader>(LiveQuestions);
        return services;
    }
}
