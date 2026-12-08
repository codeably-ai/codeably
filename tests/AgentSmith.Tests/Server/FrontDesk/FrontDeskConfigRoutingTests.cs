using AgentSmith.Application.Prompts;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.ChatThreads;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>2026-12-08-335a: a question about the installation's configuration goes to the admin conversation as a
/// change does; a project's repositories and secret names stay with read_project. Whether the model follows this is
/// proven only live; these pin the words it is given and the lines the person reads.</summary>
public sealed class FrontDeskConfigRoutingTests
{
    private static string Prompt() =>
        new EmbeddedPromptCatalog(new EnvDirectoryPromptOverrideSource(NullLogger<EnvDirectoryPromptOverrideSource>.Instance),
            NullLogger<EmbeddedPromptCatalog>.Instance).Get(PipelinePresets.FrontDeskMaster);

    [Fact]
    public void FrontDeskPrompt_ConfigurationSection_RoutesQuestionsAndChangesToTheAdminConversation()
    {
        var section = Prompt().Split("## codeably's configuration")[1].Split("\n## ")[0];

        section.Should().Contain("asks").And.Contain("wants any configuration changed")
            .And.Contain("\"which agents are configured?\"").And.Contain("read_project");
    }

    [Fact]
    public void ChatThreadReplies_AdminConversationOpened_FitsAQuestionAndAChange()
    {
        new ChatThreadReplies().Opened(InstallationScope.Name).Should().Contain("reads the configuration to answer you")
            .And.Contain("drafts any change as a proposal");
    }

    [Fact]
    public void ChatThreadReplies_AdminOnly_CoversAskingAndChanging()
    {
        new ChatThreadReplies().AdminOnly().Should().StartWith("Asking about or changing codeably's configuration");
    }
}
