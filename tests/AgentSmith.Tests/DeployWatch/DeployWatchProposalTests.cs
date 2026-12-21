using System.Text.Json;
using AgentSmith.Contracts.Deployment;
using AgentSmith.Contracts.Investigation;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.Deployment;
using AgentSmith.Server.Services.Investigations;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace AgentSmith.Tests.DeployWatch;

/// <summary>2026-12-20-7534i: an ended watch is proposed from once; per spec with a new high or medium signature, the spec's
/// approved series names the conversation that gets a fix draft keyed {watchRunId}:{specId}, marked for a person's review —
/// unless an earlier environment's watch of the version proposed it, or no approval names a conversation.</summary>
public sealed class DeployWatchProposalTests : IDisposable
{
    private const string Watch = "w-1";
    private readonly DeployWatchStore _store = new();
    private readonly FakeDrafts _drafts = new();
    private readonly Mock<IRunOutcomeReader> _outcomes = new();

    public DeployWatchProposalTests() => _outcomes.Setup(o => o.ReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new RunOutcome(RunStatuses.Success, true, "done", []));

    public void Dispose() => _store.Dispose();

    private DeployWatchProposal Proposal(IDeployWatchDrafts? drafts = null) =>
        new(_store.Repository(), _outcomes.Object, drafts ?? _drafts, new SettableClock { Now = DeployWatchStore.Settled.AddHours(1) });

    private static string Finding(params string[] specs) => JsonSerializer.Serialize(new DeployWatchFinding([
        .. specs.Select(s => new DeployWatchSignature($"NullReferenceException in Cart.Total ({s})", true, s, "high",
            [new FindingEvidence("grafana", "{app=\"api\"} |= \"Exception\"", "12 lines after, 0 before")], ["src/Cart.cs"])),
        new DeployWatchSignature("TimeoutException in Search", true, "2026-12-20-9999a", "low", [], [])]));

    private static ApprovedSeries Approval(string series, string conversation, string ticket = "42") => new()
    {
        Tracker = "github", TicketKey = $"github-{ticket}", SeriesId = series, TicketId = ticket, Project = "p",
        ApprovedAt = DeployWatchStore.Settled.AddDays(-1), ApprovedInConversation = conversation, ApprovedBy = "ann",
    };

    [Fact]
    public async Task DeployWatchProposal_ClaimedTwice_ProposesOnce()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1", watch: Watch, finding: Finding("2026-12-20-7534a")),
            Approval("2026-12-20-7534", "conv-a"));

        await Task.WhenAll(Proposal().ProposeAsync(10, default), Proposal().ProposeAsync(10, default));
        await Proposal().ProposeAsync(10, default);

        _drafts.Proposed.Should().ContainSingle().Which.Key.Should().Be($"{Watch}:2026-12-20-7534a");
        (await _store.RecordAsync("d-1")).Note.Should().Contain("fix for 2026-12-20-7534a proposed in conversation conv-a")
            .And.NotContain("9999a", "a low-confidence signature proposes nothing");
    }

    [Fact]
    public async Task DeployWatchProposal_SpecProposedEarlier_IsSkipped()
    {
        await _store.AddAsync(
            DeployWatchStore.Green("d-test", environment: "test", watch: "w-0", delivered: DeployWatchStore.Settled.AddHours(-2).UtcTicks),
            DeployWatchStore.Green("d-1", watch: Watch, finding: Finding("2026-12-20-7534a")), Approval("2026-12-20-7534", "conv-a"),
            new SpecDialogProposal { SessionId = "conv-a", RunId = "w-0:2026-12-20-7534a", ProposalJson = "{}" });
        await using (var db = _store.Context())
            await db.Set<DeployRecord>().Where(r => r.RunId == "d-test").ExecuteUpdateAsync(u => u.SetProperty(r => r.WatchProposedAtTicks, 1L));

        await Proposal().ProposeAsync(10, default);

        _drafts.Proposed.Should().BeEmpty("the test environment's watch of v2 proposed it already");
        (await _store.RecordAsync("d-1")).Note.Should().Contain("not proposed again");
    }

    [Fact]
    public async Task DeployWatchProposal_NoApprovedSeries_StaysOnRunPage()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1", watch: Watch, finding: Finding("2026-12-20-7534a")));

        await Proposal().ProposeAsync(10, default);

        _drafts.Proposed.Should().BeEmpty();
        (await _store.RecordAsync("d-1")).Note.Should().Contain($"fix for 2026-12-20-7534a stays on run {Watch}: no approved series");
    }

    [Fact]
    public async Task DeployWatchProposal_TwoSpecs_StoresTwoDrafts()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1", watch: Watch, finding: Finding("2026-12-20-7534a", "2026-12-20-1111")),
            Approval("2026-12-20-7534", "conv-a"), Approval("2026-12-20-1111", "conv-b", "43"));

        await Proposal().ProposeAsync(10, default);

        _drafts.Proposed.Select(p => (p.Conversation, p.Key)).Should().BeEquivalentTo(new[]
            { ("conv-a", $"{Watch}:2026-12-20-7534a"), ("conv-b", $"{Watch}:2026-12-20-1111") });
        _drafts.Proposed.Select(p => p.Draft.Draft.Requires.Single()).Should().BeEquivalentTo(["2026-12-20-7534a", "2026-12-20-1111"]);
    }

    [Fact]
    public async Task DeployWatchProposal_Draft_CarriesHumanReview()
    {
        await using var context = _store.Context();
        var harness = new SpecDialogDecisionHarness(context, sink: Mock.Of<IOutcomeSink>());
        var state = await harness.OpenAsync("dashboard", "d-7534i");
        await _store.AddAsync(DeployWatchStore.Green("d-1", watch: Watch, finding: Finding("2026-12-20-7534a")),
            Approval("2026-12-20-7534", state.JobId));
        var drafts = new ConversationDeployWatchDrafts(harness.Repository, harness.Sessions, harness.Proposals, harness.Flow(),
            new ConversationReviewMark(_store.Scopes));

        await Proposal(drafts).ProposeAsync(10, default);

        (await harness.Proposals.AwaitingIdAsync(state, default)).Should().NotBeNull("the fix draft awaits a decision");
        (await new ConversationReviewMark(_store.Scopes).IsMarkedAsync(state.JobId, default)).Should().BeTrue(
            "its filing waits for a person, as an investigation's fix does");
        await using var db = _store.Context();
        (await db.Set<SpecDialogProposal>().AnyAsync(p => p.RunId == $"{Watch}:2026-12-20-7534a")).Should().BeTrue();
    }

    private sealed class FakeDrafts : IDeployWatchDrafts
    {
        public List<(string Conversation, string Key, SpecOutcome Draft)> Proposed { get; } = [];

        public Task<string?> ProposeAsync(string conversation, string key, SpecOutcome draft, CancellationToken ct)
        {
            lock (Proposed) Proposed.Add((conversation, key, draft));
            return Task.FromResult<string?>(null);
        }
    }
}
