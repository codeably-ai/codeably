using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-08-c513b: the design master's reply is sent as the model's, so Slack is given mrkdwn.</summary>
public sealed class SpecDialogMessengerReplyTests
{
    [Theory]
    [InlineData("slack", "*done*")]
    [InlineData("teams", "**done**")]
    public async Task SpecDialogMessenger_Reply_DeliveredInThePlatformsShapesAndMirroredAsTheModels(string platform, string delivered)
    {
        var adapter = new Mock<IPlatformAdapter>();
        adapter.SetupGet(a => a.Platform).Returns(platform);
        var mirror = new Mock<IChatThreadMirror>();
        var messenger = new SpecDialogMessenger([adapter.Object], NullLogger<SpecDialogMessenger>.Instance, mirror.Object);

        await messenger.SendReplyAsync(platform, "C1", "T1", "**done**", default);

        adapter.Verify(a => a.SendInfoAsync("C1", It.IsAny<string>(), delivered, "T1", It.IsAny<CancellationToken>()));
        mirror.Verify(m => m.ReplyAsync("T1", "**done**", It.IsAny<CancellationToken>()));
        mirror.Verify(m => m.TextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Converted first, defused last: the heading's bold marks cannot glue a broadcast back together.
    [Fact]
    public async Task SpecDialogMessenger_Reply_ToSlack_CannotBroadcast()
    {
        var adapter = new Mock<IPlatformAdapter>();
        adapter.SetupGet(a => a.Platform).Returns("slack");
        var messenger = new SpecDialogMessenger([adapter.Object], NullLogger<SpecDialogMessenger>.Instance);

        await messenger.SendReplyAsync("slack", "C1", "T1", "# <**!channel**>", default);

        adapter.Verify(a => a.SendInfoAsync("C1", It.IsAny<string>(), It.Is<string>(t => !t.Contains("<!")), "T1",
            It.IsAny<CancellationToken>()));
    }
}
