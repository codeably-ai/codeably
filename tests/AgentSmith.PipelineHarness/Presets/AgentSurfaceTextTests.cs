using System.Text.Json;
using System.Text.RegularExpressions;
using AgentSmith.Application.Prompts;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Services;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.Server.Models;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-06-9801b: a design turn an agent started, rendered through the real composition and the embedded catalog as
/// the golden pins render the dashboard's. It names no composer, card, click or File button, still describes
/// offer_filing (so filing waits for its offer), and stays under the ceiling a first turn on an upload keeps.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed partial class AgentSurfaceTextTests
{
    [GeneratedRegex(@"\bcomposer\b|\bcards?\b|\bclick(s|ed)?\b|\bFile button\b|\bshows File\b|\bheading above\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex SurfaceWording();

    [Fact]
    public async Task UnboundFirstTurn_AgentSurface_NamesNoComposerCardClickOrFileButton()
    {
        var (messages, options) = await FirstCallAsync(DesignTurnGoldenFixture.UnboundAsync);

        var rendered = DesignTurnRendering.Of(messages, options);

        SurfaceWording().Matches(rendered).Select(m => m.Value).Should().BeEmpty();
        rendered.Should().Contain("an agent that acts for\nthe person these instructions call the operator")
            .And.Contain("=== tool " + OfferFilingToolHost.Name + " ===\n" + OfferFilingToolHost.AgentDescription);
    }

    [Fact]
    public async Task TicketBoundTurn_AgentSurface_NamesNoComposerCardClickOrFileButton()
    {
        var (messages, options) = await FirstCallAsync(DesignTurnGoldenFixture.BoundAsync);

        SurfaceWording().Matches(DesignTurnRendering.Of(messages, options)).Select(m => m.Value).Should().BeEmpty();
    }

    [Fact]
    public async Task EmbeddedDesignPartner_OutsideItsSurfaceTokens_StillNamesOfferFiling()
    {
        await using var harness = DesignTurnGoldenFixture.Build();
        var body = harness.Services.GetRequiredService<IPromptCatalog>().Get("design-partner-master");

        var untokened = SurfacePromptTokens.For(TurnSurface.Person).Keys
            .Aggregate(body, (text, token) => text.Replace("{" + token + "}", string.Empty, StringComparison.Ordinal));

        body.Should().Contain("{" + SurfacePromptTokens.FilingOffer + "}");
        OfferFilingToolHost.DescribedIn(untokened).Should().BeTrue("filing waits for an offer on both surfaces");
    }

    [Fact]
    public async Task UnboundFirstTurn_AgentSurface_StaysUnderTheCeiling()
    {
        var (messages, options) = await FirstCallAsync(DesignTurnGoldenFixture.UnboundAsync);

        var system = messages.Where(m => m.Role == ChatRole.System).Sum(m => m.Text?.Length ?? 0);
        var user = messages.Where(m => m.Role == ChatRole.User).Sum(m => m.Text?.Length ?? 0);
        var tools = (options?.Tools ?? []).OfType<AIFunction>()
            .Sum(t => t.Name.Length + (t.Description?.Length ?? 0) + JsonSerializer.Serialize(t.JsonSchema).Length);
        // The same ceiling SpecDialogWorkPictureTests holds the dashboard's first turn to.
        (system + user + tools).Should().BeLessThan(42000, "a first design turn carries only what it can use");
    }

    private static async Task<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> FirstCallAsync(
        Func<RealCompositionHarness, Task<ConversationState>> open)
    {
        await using var harness = DesignTurnGoldenFixture.Build();
        var state = await open(harness);
        harness.ChatClient.EnqueueText("Noted.");
        await DesignTurnGoldenFixture.TurnAsync(harness, state, TurnSurface.Agent);
        return ([.. harness.ChatClient.CallMessages[0]], harness.ChatClient.FirstOptions);
    }
}
