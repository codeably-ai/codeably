using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Tools;

public sealed class HumanToolHostTests
{
    [Fact]
    public void GetTools_AnyPhase_ReturnsAskHumanTool()
    {
        var host = new HumanToolHost();

        foreach (var phase in Enum.GetValues<SkillExecutionPhase>())
        {
            var names = host.GetTools(phase, null).Select(f => f.Name).ToList();
            names.Should().BeEquivalentTo(new[] { "ask_human" }, $"phase {phase} should expose only ask_human");
        }
    }

    [Fact]
    public async Task AskHuman_DelegatesToDialogueTransport()
    {
        var transport = new Mock<IDialogueTransport>();
        transport
            .Setup(t => t.WaitForAnswerAsync("job-1", It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DialogAnswer("qid", "yes", null, DateTimeOffset.UtcNow, "operator"));
        var host = new HumanToolHost(transport.Object, jobId: "job-1");

        var result = await host.AskHuman("Proceed?");

        result.Should().Be("Answer: yes");
        transport.Verify(
            t => t.PublishQuestionAsync("job-1", It.IsAny<DialogQuestion>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AskHuman_NoTransportConfigured_ReturnsStructuredError()
    {
        var host = new HumanToolHost();

        var result = await host.AskHuman("Proceed?");

        result.Should().StartWith("Error:").And.Contain("Dialogue transport not configured");
    }
}

/// <summary>2026-12-07-77d3d: ask_human's questions asked together — one publish, one wait, one answer in order.</summary>
public sealed class HumanToolHostBatchTests
{
    private readonly Mock<IDialogueTransport> _transport = new();
    private readonly List<DialogQuestion> _published = [];

    public HumanToolHostBatchTests()
    {
        _transport.Setup(t => t.PublishQuestionAsync(It.IsAny<string>(), It.IsAny<DialogQuestion>(), It.IsAny<CancellationToken>()))
            .Callback<string, DialogQuestion, CancellationToken>((_, q, _) => _published.Add(q));
        _transport.Setup(t => t.WaitForAnswerAsync("job-1", It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DialogAnswer("q", "1. Field visits\n2. Database", null, DateTimeOffset.UtcNow, "operator"));
    }

    [Fact]
    public async Task AskHuman_Batch_PublishesOnceAndReturnsTheAnswers()
    {
        var host = new HumanToolHost(_transport.Object, "job-1");

        var result = await host.AskHuman("Before I start, two things.", questions:
        [
            new("What is the app called?", [new("Field visits", "From your description"), new("Site log")], 0),
            new("Anything else to know?"),
        ]);

        result.Should().Be("Answer: 1. Field visits\n2. Database");
        var asked = _published.Should().ContainSingle("a batch is one question, one wait").Subject;
        asked.Text.Should().Be("Before I start, two things.");
        asked.Type.Should().Be(QuestionType.Choice);
        asked.Batch.Should().HaveCount(2);
        asked.Batch![0].Choices![0].Should().Be(new DialogChoice("Field visits", "From your description"));
        asked.Batch[0].RecommendedIndex.Should().Be(0);
        asked.Batch[1].Choices.Should().BeNull("a question without choices is answered in words");
        _transport.Verify(t => t.WaitForAnswerAsync("job-1", asked.QuestionId, It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // The model writes the batch as JSON; the tool's schema binds it to the questions list.
    [Fact]
    public async Task AskHumanTool_BatchAsTheModelWritesIt_BindsEveryQuestion()
    {
        var tool = new HumanToolHost(_transport.Object, "job-1").GetTools(null, null).Single();
        using var args = System.Text.Json.JsonDocument.Parse("""
            {"question":"Two things.","questions":[
              {"question":"Data?","choices":[{"label":"Database","description":"Own schema"},{"label":"Browser"}],"recommended_index":0},
              {"question":"Anything else?"}]}
            """);

        await tool.InvokeAsync(new Microsoft.Extensions.AI.AIFunctionArguments(
            args.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone())));

        var asked = _published.Should().ContainSingle().Subject;
        asked.Batch!.Select(q => q.Text).Should().Equal("Data?", "Anything else?");
        asked.Batch[0].Choices.Should().Equal(new DialogChoice("Database", "Own schema"), new DialogChoice("Browser"));
        asked.Batch[0].RecommendedIndex.Should().Be(0);
        tool.JsonSchema.GetRawText().Should().Contain("questions").And.Contain("recommended_index");
    }

    [Fact]
    public async Task AskHuman_BatchOverTheLimit_IsRefusedNamingTheKey()
    {
        var host = new HumanToolHost(_transport.Object, "job-1", questionBatchMax: 2);

        var result = await host.AskHuman("Three things.", questions: [new("A?"), new("B?"), new("C?")]);

        result.Should().StartWith("Error:").And.Contain("at most 2").And.Contain("dialogue.question_batch_max");
        _published.Should().BeEmpty("a refused batch is not asked");
    }

    [Fact]
    public async Task AskHuman_SingleForm_CarriesNoBatch()
    {
        var host = new HumanToolHost(_transport.Object, "job-1");

        await host.AskHuman("Proceed?", choices: [new("Yes"), new("No")], recommended_index: 1);

        var asked = _published.Should().ContainSingle().Subject;
        asked.Batch.Should().BeNull();
        asked.Choices.Should().HaveCount(2);
        asked.RecommendedIndex.Should().Be(1);
    }
}
