using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.Series;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;

namespace AgentSmith.Tests.Server;

/// <summary>2026-12-07-dce3a: an answer may name the question it answers; one naming a question the run no longer asks is refused.</summary>
public sealed class RunAnswerQuestionIdTests
{
    private readonly Mock<IDialogueTransport> _transport = new();
    private readonly Mock<IRunCheckpointStore> _checkpoints = new();

    public RunAnswerQuestionIdTests() =>
        _checkpoints.Setup(c => c.GetByRunIdAsync("r-1", It.IsAny<CancellationToken>())).ReturnsAsync(new RunCheckpointRecord(
            "r-1", "alpha", "42", null, "code", "job-1", "q-new", "{}", "[]", "{}", 1, DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddHours(1), null));

    [Fact]
    public async Task RunAnswer_QuestionIdOfAnotherQuestion_Is409AndPublishesNothing()
    {
        var result = await AnswerAsync("q-old");

        result.Should().BeOfType<Conflict<string>>().Which.Value.Should().Be("The run asks a different question now; reload it and answer that one.");
        _transport.Verify(t => t.PublishAnswerAsync(It.IsAny<string>(), It.IsAny<DialogAnswer>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAnswer_MatchingQuestionId_IsAccepted()
    {
        var result = await AnswerAsync("q-new");

        result.Should().BeOfType<Accepted>();
        _transport.Verify(t => t.PublishAnswerAsync("job-1", It.Is<DialogAnswer>(a => a.QuestionId == "q-new"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAnswer_NoQuestionId_AnswersTheCurrentQuestion()
    {
        var result = await AnswerAsync(null);

        result.Should().BeOfType<Accepted>();
        _transport.Verify(t => t.PublishAnswerAsync("job-1", It.Is<DialogAnswer>(a => a.QuestionId == "q-new"), It.IsAny<CancellationToken>()), Times.Once);
    }

    private Task<IResult> AnswerAsync(string? questionId) =>
        RunControlEndpoints.AnswerAsync("r-1", new RunControlEndpoints.AnswerRequest("yes", QuestionId: questionId), _checkpoints.Object,
            _transport.Object, new SeriesLedRun(Mock.Of<ISeriesRunStore>(), new AgentSmithConfig()), new DefaultHttpContext(),
            new AgentSmith.Application.Services.Secrets.SecretAnswer(new AgentSmith.Application.Services.Secrets.NoProjectSecretStates()), default);
}
