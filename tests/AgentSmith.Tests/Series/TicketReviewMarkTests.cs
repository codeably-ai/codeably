using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Filing;
using AgentSmith.Application.Services.Series;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Series;

/// <summary>2026-12-20-7534h: a ticket whose fix an investigation proposed waits for a person — a series under review none
/// over it reviews each pull request; end and each stay as they are.</summary>
public sealed class TicketReviewMarkTests
{
    private readonly InMemorySeriesRunStore _store = new();
    private readonly Marks _marks = new();
    private readonly SettableClock _clock = new() { Now = SeriesRecords.T };

    private static ResolvedProject Project(ReviewMode review) => new() { Name = "sample", Review = review };

    private TicketReviewMark Mark => new(_marks, _store);

    private SeriesMembership Membership => new(_store, _clock, Mark);

    private async Task<SeriesRunRecord> FileAsync(ReviewMode review, bool humanReview, params string[] ids)
    {
        var pipeline = new PipelineContext();
        var request = new FilingRequest("conv-1", "operator", [], [], null, MayStartRuns: true) { HumanReview = humanReview };
        await Membership.WriteAsync(pipeline, request, Project(review),
            [.. ids.Select(i => new FiledTicket($"https://tracker/{i}", $"ticket {i}") { TicketId = i, Key = $"SCRUM-{i}" })], default);
        return _store.Records.Values.Should().ContainSingle().Subject;
    }

    [Fact]
    public async Task SeriesMembership_MarkedTicketUnderNone_OpensWithEach()
    {
        (await FileAsync(ReviewMode.None, humanReview: true, "7", "8")).Review.Should().Be(ReviewMode.Each);
        _marks.Keys.Should().HaveCount(2, "a marked filing marks every ticket it filed");
    }

    [Fact]
    public async Task SeriesMembership_AlreadyMarkedTicketUnderNone_OpensWithEach()
    {
        await Mark.MarkAsync(Project(ReviewMode.None), "7", default);

        (await FileAsync(ReviewMode.None, humanReview: false, "7", "8")).Review.Should().Be(ReviewMode.Each);
    }

    [Fact]
    public async Task SeriesMembership_MarkedTicketUnderEnd_KeepsEnd()
    {
        (await FileAsync(ReviewMode.End, humanReview: true, "7", "8")).Review.Should().Be(ReviewMode.End,
            "a person reviews the series' pull request already");
    }

    [Fact]
    public async Task SeriesMembership_UnmarkedFilingUnderNone_StaysNone()
    {
        (await FileAsync(ReviewMode.None, humanReview: false, "7", "8")).Review.Should().Be(ReviewMode.None);
    }

    [Fact]
    public async Task SeriesOfOne_MarkedTicket_OpensWithEach()
    {
        await Mark.MarkAsync(Project(ReviewMode.None), "7", default);
        var one = new SeriesOfOne(_store, Membership, Mock.Of<ISeriesConversation>(), _clock);

        await one.OpenAsync(Project(ReviewMode.None), "7", "Fix the login", default);

        _store.Records.Values.Should().ContainSingle().Which.Review.Should().Be(ReviewMode.Each);
    }

    [Fact]
    public async Task TicketMark_ActiveSeriesUnderNone_RaisedToEach()
    {
        await _store.OpenAsync(SeriesRecords.Running("sr-none") with { Review = ReviewMode.None }, default);
        await _store.OpenAsync(SeriesRecords.Running("sr-end") with { Review = ReviewMode.End }, default);
        await _store.OpenAsync(SeriesRecords.Running("sr-done") with { Review = ReviewMode.None, State = SeriesRunStates.Done }, default);

        await Mark.MarkAsync(Project(ReviewMode.None), "44", default);

        (_store.Records["sr-none"].Review, _store.Records["sr-end"].Review, _store.Records["sr-done"].Review)
            .Should().Be((ReviewMode.Each, ReviewMode.End, ReviewMode.None));
    }

    private sealed class Marks : ITicketReviewMarks
    {
        public HashSet<string> Keys { get; } = [];

        public Task<bool> IsMarkedAsync(string project, string ticketKey, CancellationToken ct) =>
            Task.FromResult(Keys.Contains($"{project}/{ticketKey}"));

        public Task MarkAsync(string project, string ticketKey, CancellationToken ct)
        {
            Keys.Add($"{project}/{ticketKey}");
            return Task.CompletedTask;
        }
    }
}
