using AgentSmith.Application.Prompts;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>
/// 2026-12-08-1ff0: the front desk reaches the admin conversation through its own tool, never a name a person could
/// type, and tells them an opened conversation runs right here — "there" read as somewhere else.
/// </summary>
public sealed class FrontDeskPromptTests
{
    private static string Prompt()
    {
        using var stream = typeof(EmbeddedPromptCatalog).Assembly.GetManifestResourceStream(
            $"AgentSmith.Application.Prompts.Resources.{PipelinePresets.FrontDeskMaster}.md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Fact]
    public void FrontDeskPrompt_UsesTheAdminToolAndNeverTheStoredLabel() =>
        Prompt().Should().Contain("open_admin_conversation").And.NotContain(InstallationScope.Name);

    [Fact]
    public void FrontDeskPrompt_SaysAnOpenedConversationRunsHere() =>
        Prompt().Should().Contain("open right here").And.Contain("keep writing in this")
            .And.Contain("the dashboard is only a\nsecond place");
}
