using AgentSmith.Application.Services.Pocs.Variables;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Variables;

/// <summary>2026-12-14-666cd: a question asking for a PoC variable is answered only by the fixed text, once the PoC holds the
/// value readable and set after the ask; before, it is refused with where to store it.</summary>
public sealed class PocVariableAnswerTests
{
    private static readonly DateTimeOffset Asked = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly DialogPocVariable Maps = new("MAPS_API_KEY", true);

    [Fact]
    public async Task FixedText_OnceSetAfterTheAsk_SaysSoWithoutAValue()
    {
        var answer = Answer(new PocVariableState("MAPS_API_KEY", true, "ann", Asked.AddMinutes(1), true));

        (await answer.FixedTextAsync(7, Maps, Asked, default)).Should().Be("MAPS_API_KEY is set as a PoC secret of shop (by ann).");
        (await answer.RefusalAsync(7, Maps, Asked, default)).Should().BeNull();
    }

    [Fact]
    public async Task Refusal_BeforeTheValueIsStored_SaysWhereToStoreIt()
    {
        var answer = Answer();

        (await answer.FixedTextAsync(7, Maps, Asked, default)).Should().BeNull();
        (await answer.RefusalAsync(7, Maps, Asked, default)).Should().Contain("MAPS_API_KEY is not stored for this question yet")
            .And.Contain("question card");
        (await answer.RefusalAsync(7, null, Asked, default)).Should().BeNull("another question is not this rule's");
    }

    [Fact]
    public async Task FixedText_AValueSetBeforeTheAsk_DoesNotAnswer()
    {
        var answer = Answer(new PocVariableState("MAPS_API_KEY", true, "ann", Asked.AddMinutes(-5), true));

        (await answer.FixedTextAsync(7, Maps, Asked, default)).Should().BeNull();
    }

    [Fact]
    public async Task FixedText_APlainVariable_IsSaidPlain() =>
        (await Answer(new PocVariableState("LOG_LEVEL", false, "ann", Asked.AddMinutes(1), true))
            .FixedTextAsync(7, new DialogPocVariable("LOG_LEVEL", false), Asked, default)).Should().Contain("a PoC variable of shop");

    private static PocVariableAnswer Answer(params PocVariableState[] held)
    {
        IReadOnlyList<PocVariableState> states = held;
        return new PocVariableAnswer(Mock.Of<IPocVariableStates>(s => s.ReadAsync(7, It.IsAny<CancellationToken>()) == Task.FromResult(states)),
            Mock.Of<IPocVariableStore>(s => s.ReadAsync(7, It.IsAny<CancellationToken>())
                == Task.FromResult<PocVariableSubject?>(new PocVariableSubject(7, "shop", "poc-ann", "main", null, null))));
    }
}
