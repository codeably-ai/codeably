using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-14-666cm: a removed PoC's conversations lose their uploads too — only theirs — before they close.</summary>
public sealed class PocChatRemovalTests
{
    [Fact]
    public async Task Remove_DeletesTheUploadsOfThePocsConversations_AndSaysHowMany()
    {
        var chats = new Mock<IPocChatStore>();
        IReadOnlyList<string> conversations = ["s-1", "s-2"];
        chats.Setup(c => c.ConversationsAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(conversations);
        chats.Setup(c => c.DeleteUploadsAsync(conversations, It.IsAny<CancellationToken>())).ReturnsAsync(3);
        var held = new Mock<IHeldSandboxRegister>();

        var line = await new PocChatRemoval(chats.Object, held.Object).RemoveAsync(7, default);

        line.Should().Contain("2 conversation(s) are closed").And.Contain("3 uploaded file(s) deleted");
        chats.Verify(c => c.DeleteUploadsAsync(conversations, It.IsAny<CancellationToken>()), Times.Once);
        chats.Verify(c => c.CloseAsync(7, It.IsAny<CancellationToken>()), Times.Once);
        held.Verify(h => h.ReleaseConversationAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
