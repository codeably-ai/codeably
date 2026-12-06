using AgentSmith.Application.Models;
using AgentSmith.Application.Prompts;
using AgentSmith.Application.Services.SpecDialog.Surface;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// 2026-12-06-9801b: the design turn reads its surface. A person's turn keeps every text it had; an agent's turn gets
/// the agent's prompt paragraphs and tool texts, and filing still waits for offer_filing on both.
/// </summary>
public sealed class TurnSurfaceTextTests
{
    private static readonly SpecDraft Spec = new("order-state", "The API returns the state.", "spec: order-state", []);

    [Theory]
    [InlineData(TurnSurface.Agent)]
    [InlineData(TurnSurface.Person)]
    public void DesignTurnSurface_Of_ReadsTheSeededSurface(TurnSurface surface)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.TurnSurface, surface);

        DesignTurnSurface.Of(pipeline).Should().Be(surface);
    }

    [Fact]
    public void DesignTurnSurface_Of_NothingSeeded_IsPerson() =>
        DesignTurnSurface.Of(new PipelineContext()).Should().Be(TurnSurface.Person);

    [Fact]
    public void SurfacePromptTokens_For_BindsEveryTokenOnBothSurfaces_AndAPersonGetsItsParagraphs()
    {
        var person = SurfacePromptTokens.For(TurnSurface.Person);
        var agent = SurfacePromptTokens.For(TurnSurface.Agent);

        person.Keys.Should().BeEquivalentTo(agent.Keys).And.BeSubsetOf(MasterPromptTokens.All);
        person[SurfacePromptTokens.Role].Should().Be(PersonSurfacePrompt.Role);
        agent[SurfacePromptTokens.FilingOffer].Should().Be(AgentSurfacePrompt.FilingOffer).And.Contain(OfferFilingToolHost.Name);
        agent.Values.Should().OnlyContain(v => !person.Values.Contains(v), "every agent paragraph differs from the person's");
    }

    [Fact]
    public async Task OfferFiling_AgentSurface_DescribesTheCounterpartsDecision()
    {
        var tool = Host(TurnSurface.Agent, out var slot);

        tool.Description.Should().Be(OfferFilingToolHost.AgentDescription);
        (await OfferAsync(tool)).Should().Be(OfferFilingToolHost.AgentOffered);
        slot.Offer.Should().NotBeNull("the offer is the same one on both surfaces");
    }

    [Fact]
    public async Task OfferFiling_PersonSurface_KeepsItsTexts()
    {
        var tool = Host(TurnSurface.Person, out _);

        tool.Description.Should().StartWith("Offers the operator to file the draft as it stands now. The composer");
        (await OfferAsync(tool)).Should().Be(OfferFilingToolHost.PersonOffered);
    }

    [Theory]
    [InlineData(TurnSurface.Agent, MergedDialogTools.AgentNameDescription)]
    [InlineData(TurnSurface.Person, MergedDialogTools.PersonNameDescription)]
    public void NameConversation_TheSurface_ChoosesItsDescription(TurnSurface surface, string expected) =>
        MergedDialogTools.NameConversation(null, surface).Description.Should().Be(expected);

    [Theory]
    [InlineData(TurnSurface.Agent, MergedDialogTools.AgentOpenQuestionsDescription)]
    [InlineData(TurnSurface.Person, MergedDialogTools.PersonOpenQuestionsDescription)]
    public void StateWorkPicture_TheSurface_ChoosesTheQuestionsDescription(TurnSurface surface, string expected) =>
        MergedDialogTools.StateWorkPicture(null, null, surface).JsonSchema.GetProperty("properties")
            .GetProperty("open_questions").GetProperty("description").GetString().Should().Be(expected);

    [Theory]
    [InlineData(TurnSurface.Agent)]
    [InlineData(TurnSurface.Person)]
    public void TicketActTools_OfferLed_IsTheSameOnBothSurfaces(TurnSurface surface)
    {
        var catalog = new Mock<IPromptCatalog>();
        catalog.Setup(c => c.Get("design-partner-master")).Returns("before any `offer_filing`:\n{SurfaceFilingOffer}");
        var slot = new SpecDialogReplySlot();
        var context = new AgenticMasterContext("design-partner-master",
            new Repository(new BranchName("main"), "/tmp"), string.Empty, new AgentConfig { Type = "claude" }, new PipelineContext());
        context.Pipeline.Set(ContextKeys.SpecDialogReplySlot, slot);
        context.Pipeline.Set(ContextKeys.TurnSurface, surface);

        var tools = new TicketActToolsFactory(Handlers.MasterHandlerFixture.Verification(),
            Handlers.MasterHandlerFixture.ProposalWrites(), prompts: catalog.Object).Tools(context);

        slot.OfferLed.Should().BeTrue();
        tools.OfType<AIFunction>().Single(t => t.Name == OfferFilingToolHost.Name).Description
            .Should().Be(surface == TurnSurface.Agent ? OfferFilingToolHost.AgentDescription : Host(TurnSurface.Person, out _).Description);
    }

    private static AIFunction Host(TurnSurface surface, out SpecDialogReplySlot slot)
    {
        slot = new SpecDialogReplySlot();
        slot.Proposal.Seed(new ProposalDraft { Specs = [new DraftSpec(Spec, Parent: false)] }, changed: true);
        return new OfferFilingToolHost(slot, surface).GetTools(null, null).Single();
    }

    private static async Task<string> OfferAsync(AIFunction tool) =>
        (await tool.InvokeAsync(new AIFunctionArguments { ["line"] = "Files one spec." }))!.ToString()!;
}
