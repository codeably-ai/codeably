using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.Variables;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Dialogue;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-14-666cd: request_variable publishes a question naming the PoC variable and waits as ask_human does;
/// before a PoC exists and for a name the variables rule refuses, it asks nothing.</summary>
public sealed class RequestVariableToolTests
{
    private readonly Mock<IDialogueTransport> _transport = new();
    private readonly PocVariableRules _rules = new(new SecretNameRule());

    [Fact]
    public async Task RequestVariable_PublishesAPocVariableQuestion_AndReturnsTheAnswer()
    {
        DialogQuestion? asked = null;
        _transport.Setup(t => t.PublishQuestionAsync("job-1", It.IsAny<DialogQuestion>(), It.IsAny<CancellationToken>()))
            .Callback<string, DialogQuestion, CancellationToken>((_, q, _) => asked = q).Returns(Task.CompletedTask);
        _transport.Setup(t => t.WaitForAnswerAsync("job-1", It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DialogAnswer("q", "MAPS_API_KEY is set as a PoC secret of shop (by ann).", null, DateTimeOffset.UtcNow, "ann"));

        var said = await Tool(7).RequestVariable("MAPS_API_KEY", true, "The map needs a key of the map service.");

        asked!.PocVariable.Should().Be(new DialogPocVariable("MAPS_API_KEY", true));
        asked.Text.Should().Be("The map needs a key of the map service.");
        said.Should().Be("Answer: MAPS_API_KEY is set as a PoC secret of shop (by ann).");
    }

    [Theory]
    [InlineData(null, "MAPS_API_KEY", "no PoC yet")]
    [InlineData(7L, "maps_key", "no PoC variable name")]
    [InlineData(7L, "POC_VIEW_KEY", "reserved")]
    [InlineData(7L, "DB_URL", "reserved")]
    public async Task RequestVariable_WithoutAPoc_OrABadName_AsksNothing(long? pocId, string name, string said)
    {
        (await Tool(pocId).RequestVariable(name, true, "why")).Should().StartWith("Error:").And.Contain(said);

        _transport.Verify(t => t.PublishQuestionAsync(It.IsAny<string>(), It.IsAny<DialogQuestion>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private RequestVariableToolHost Tool(long? pocId) => new(new PocBuildTurn("conv-1", "ann", pocId), _rules, _transport.Object, "job-1");
}
