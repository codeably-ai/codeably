using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Admin.Config;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// 2026-12-08-8126a: a configuration change is approved on the dashboard, never from chat. An approval that came with a
/// chat act assertion is refused before the claim, so the proposal keeps waiting; the config sink refuses it again.
/// Work it out proposals keep chat approval.
/// </summary>
public sealed class ConfigApprovalFromChatTests : IDisposable
{
    private const string Platform = DispatcherDefaults.PlatformDashboard;
    private const string Thread = "th-8126a";
    private static readonly ConfigChangeOutcome Config =
        new([new ConfigChangeItem(ConfigChangeItem.Upsert, "connections", "github", "{}", null)]);

    private readonly SqliteConnection _connection;
    private readonly AgentSmithDbContext _context;
    private readonly Mock<IOutcomeSink> _sink = new();

    public ConfigApprovalFromChatTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _context = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        MigratedStoreTemplate.CopyInto(_context);
        _sink.Setup(s => s.AcceptAsync(It.IsAny<ConversationState>(), It.IsAny<OutcomeProposal>(), It.IsAny<bool>(),
            It.IsAny<CancellationToken>(), It.IsAny<string?>())).ReturnsAsync(OutcomeAcceptance.Acted);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task SpecDialogDecisionPath_ConfigApprovalByChatAct_RefusedAndStillAwaiting()
    {
        var (state, id) = await ProposedAsync(InstallationScope.Name, Config);

        var decided = await Harness().Decisions(Grants(byChatAct: true)).DecideAsync(state, SpecDialogDecision.Approved, id, false, default);

        decided.Should().Be(SpecDialogDecided.Refused);
        Filed().Should().Be(0, "nothing is claimed or applied");
        (await StoredProposals.ByIdAsync(_context, id))!.State.Should().Be(SpecDialogProposalClaim.Awaiting, "the dashboard can still approve it");
        (await TranscriptAsync()).Should().Contain(t => t.Kind == SpecDialogTurnKind.Notice && t.Text == SpecDialogApprovalRefusal.ConfigFromChat);
    }

    [Fact]
    public async Task SpecDialogDecisionPath_ConfigApprovalFromDashboard_Applies()
    {
        var (state, id) = await ProposedAsync(InstallationScope.Name, Config);

        var decided = await Harness().Decisions(Grants(byChatAct: false)).DecideAsync(state, SpecDialogDecision.Approved, id, false, default);

        decided.Should().Be(SpecDialogDecided.Decided);
        Filed().Should().Be(1);
    }

    [Fact]
    public async Task SpecDialogDecisionPath_RefusedFromChatThenApprovedOnTheDashboard_Applies()
    {
        var (state, id) = await ProposedAsync(InstallationScope.Name, Config);
        await Harness().Decisions(Grants(byChatAct: true)).DecideAsync(state, SpecDialogDecision.Approved, id, false, default);

        var decided = await Harness().Decisions(Grants(byChatAct: false)).DecideAsync(state, SpecDialogDecision.Approved, id, false, default);

        decided.Should().Be(SpecDialogDecided.Decided, "the refused proposal kept waiting under the same id");
        Filed().Should().Be(1);
    }

    [Fact]
    public async Task SpecDialogDecisionPath_TicketApprovalByChatAct_Applies()
    {
        var (state, id) = await ProposedAsync("sample", new SpecOutcome(new SpecDraft("p1", "goal", "spec: p1", [])));

        var decided = await Harness().Decisions(Grants(byChatAct: true)).DecideAsync(state, SpecDialogDecision.Approved, id, false, default);

        decided.Should().Be(SpecDialogDecided.Decided, "Work it out proposals keep chat approval");
        Filed().Should().Be(1);
    }

    [Fact]
    public async Task SpecDialogDecisionPath_ConfigRejectByChatAct_Rejects()
    {
        var (state, id) = await ProposedAsync(InstallationScope.Name, Config);

        var decided = await Harness().Decisions(Grants(byChatAct: true)).DecideAsync(state, SpecDialogDecision.Rejected, id, false, default);

        decided.Should().Be(SpecDialogDecided.Decided, "dropping a change is never harmful");
    }

    [Fact]
    public async Task ConfigOutcomeSink_ByChatAct_RefusesWithoutARun()
    {
        var state = await Harness().Sessions.OpenAsync(Platform, "C1", Thread, "U1",
            new ActiveScope { Project = InstallationScope.Name, Repos = [] }, default);
        var apply = new Mock<IConfigApplyRun>();
        var harness = Harness();
        var sink = new ConfigOutcomeSink(apply.Object, Grants(byChatAct: true),
            new SpecDialogConfirmedSlot(new SpecDialogProposalClaim(_context)), harness.Messenger, harness.Sessions,
            null!, NullLogger<ConfigOutcomeSink>.Instance); // refused from chat before the connection check is asked

        var accepted = await sink.AcceptAsync(state, Config, mayStartRuns: false, default);

        accepted.Should().Be(OutcomeAcceptance.Refused);
        apply.Verify(a => a.RunAsync(It.IsAny<ConfigChangeOutcome>(), It.IsAny<string>(), It.IsAny<bool>(),
            It.IsAny<AgentSmith.Contracts.Models.ConnectionGrant?>()), Times.Never);
        (await TranscriptAsync()).Should().Contain(t => t.Text == SpecDialogApprovalRefusal.ConfigFromChat);
    }

    [Fact]
    public void SpecDialogApprovalRefusal_FromChat_OnlyConfigByChatAct()
    {
        SpecDialogApprovalRefusal.FromChat(Config, byChatAct: true).Should().Be(SpecDialogApprovalRefusal.ConfigFromChat);
        SpecDialogApprovalRefusal.FromChat(Config, byChatAct: false).Should().BeNull();
        SpecDialogApprovalRefusal.FromChat(new TicketCommentOutcome("c"), byChatAct: true).Should().BeNull();
    }

    private static DialogDeciderGrants Grants(bool byChatAct)
    {
        var grants = new DialogDeciderGrants();
        grants.Hold(mayWriteSecrets: false, byChatAct);
        return grants;
    }

    private SpecDialogDecisionHarness Harness() => new(_context, sink: _sink.Object);

    private async Task<(ConversationState State, string Id)> ProposedAsync(string project, OutcomeProposal proposal)
    {
        var state = await Harness().Sessions.OpenAsync(Platform, "C1", Thread, "U1",
            new ActiveScope { Project = project, Repos = [] }, default);
        await Harness().Flow().HandleAsync(state, proposal, default);
        return (state, (await Harness().Outcomes.ReadAsync(Platform, Thread, default)).ProposalId!);
    }

    private int Filed() => _sink.Invocations.Count(i => i.Method.Name == nameof(IOutcomeSink.AcceptAsync));

    private async Task<IReadOnlyList<TranscriptTurn>> TranscriptAsync() =>
        (await Harness().Sessions.GetOpenByThreadAsync(Platform, Thread, default))!.Transcript;
}
