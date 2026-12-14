using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Models;
using AgentSmith.Infrastructure.Services.Bus;
using FluentAssertions;

namespace AgentSmith.Tests.Dialogue;

/// <summary>2026-12-07-77d3d: a batch as text, on the stream, and as the tool shapes it.</summary>
public sealed class DialogQuestionBatchTests
{
    private static DialogQuestion Batch() =>
        new("q-1", QuestionType.Choice, "Before I start, two things.", null, null, null, TimeSpan.Zero)
        {
            Batch =
            [
                new("Where does it keep its data?", [new("Database", "Its own schema"), new("Only in the browser")], 0),
                new("Anything else?"),
            ],
        };

    [Fact]
    public void Plain_Batch_NumbersEachQuestionWithItsChoicesAndTheRecommendation()
    {
        var text = DialogQuestionText.Plain(Batch());

        text.Should().Be(
            "Before I start, two things.\n\n1. Where does it keep its data?\n   - Database — Its own schema (recommended)"
            + "\n   - Only in the browser\n\n2. Anything else?");
    }

    [Fact]
    public void Plain_SingleQuestion_IsItsText()
    {
        var single = new DialogQuestion("q", QuestionType.FreeText, "Proceed?", null, null, null, TimeSpan.Zero);

        DialogQuestionText.Plain(single).Should().Be("Proceed?");
    }

    [Fact]
    public void StreamFields_RoundTrip_KeepChoicesRecommendationAndBatch()
    {
        var asked = Batch() with { Choices = [new DialogChoice("Yes", "Go on")], RecommendedIndex = 0 };
        var fields = QuestionStreamFields.Of(asked).ToDictionary(e => (string)e.Name!, e => (string?)e.Value);

        var read = QuestionStreamFields.Read(BusMessage.Question("job", "q-1", asked.Text), fields);

        read.Choices.Should().Equal(new DialogChoice("Yes", "Go on"));
        read.RecommendedIndex.Should().Be(0);
        read.Batch.Should().HaveCount(2);
        read.Batch![0].Choices.Should().Equal(new DialogChoice("Database", "Its own schema"), new DialogChoice("Only in the browser"));
        read.Batch[1].Choices.Should().BeNull();
    }

    [Fact]
    public void StreamFields_NoChoices_ReadAsNone()
    {
        var single = new DialogQuestion("q", QuestionType.FreeText, "Proceed?", null, null, null, TimeSpan.Zero);
        var fields = QuestionStreamFields.Of(single).ToDictionary(e => (string)e.Name!, e => (string?)e.Value);

        var read = QuestionStreamFields.Read(BusMessage.Question("job", "q", "Proceed?"), fields);

        read.Choices.Should().BeNull();
        read.RecommendedIndex.Should().BeNull();
        read.Batch.Should().BeNull();
        read.PocVariable.Should().BeNull();
    }

    // 2026-12-14-666cd: a request_variable question carries the variable it asks for over the stream.
    [Fact]
    public void StreamFields_RoundTrip_KeepThePocVariable()
    {
        var asked = new DialogQuestion("q", QuestionType.FreeText, "The map needs a key.", null, null, null, TimeSpan.Zero)
        {
            PocVariable = new DialogPocVariable("MAPS_API_KEY", true),
        };
        var fields = QuestionStreamFields.Of(asked).ToDictionary(e => (string)e.Name!, e => (string?)e.Value);

        QuestionStreamFields.Read(BusMessage.Question("job", "q", asked.Text), fields).PocVariable
            .Should().Be(new DialogPocVariable("MAPS_API_KEY", true));
    }

    [Fact]
    public void AskHumanBatch_ShapesAndBoundsTheQuestions()
    {
        IReadOnlyList<AskHumanQuestion> two = [new("A?", [new HumanToolHost.AskHumanChoice("x", "why")], 0), new("B?")];

        AskHumanBatch.Of(two)!.Select(q => q.Text).Should().Equal("A?", "B?");
        AskHumanBatch.Of([]).Should().BeNull();
        AskHumanBatch.Choices([new HumanToolHost.AskHumanChoice("x", "why")]).Should().Equal(new DialogChoice("x", "why"));
        AskHumanBatch.Choices(null).Should().BeNull();
        AskHumanBatch.Refusal(two, 2).Should().BeNull();
        AskHumanBatch.Refusal(two, 1).Should().Contain("dialogue.question_batch_max");
    }
}
