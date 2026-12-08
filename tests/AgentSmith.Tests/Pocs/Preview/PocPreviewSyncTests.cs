using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the server pushes files into an awake preview with its sync token; a failed push leaves it unsynced,
/// and the next push sends the whole folder the caller holds, replacing the preview's; a body over
/// pocs.preview.sync_max_bytes is never sent.
/// </summary>
public sealed class PocPreviewSyncTests
{
    private readonly FakePreviewStore _store = new(PreviewRig.Subject(PocPreviewStates.Awake));
    private readonly List<(Uri Url, string Token, byte[] Body)> _posted = [];
    private PocPreviewSyncAnswer _answer = new(200, "ok");

    [Fact]
    public async Task Push_SendsTheTurnsFiles_WithTheToken_AndTouchesThePreview()
    {
        var result = await Sut().PushAsync(7, [File("src/a.js")], ["src/b.js"], [File("src/a.js")], default);

        result.Pushed.Should().BeTrue(result.Sentence);
        _posted.Should().ContainSingle().Which.Should().Match<(Uri Url, string Token, byte[] Body)>(p =>
            p.Url == new Uri("https://shop-preview.poc.example.internal/__codeably/sync") && p.Token == "sync-token");
        _store.Touched.Should().Be(1);
        _store.Recorded.Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedPush_LeavesItUnsynced_AndTheNextSendsTheWholeFolder()
    {
        _answer = new PocPreviewSyncAnswer(502, "bad gateway");
        (await Sut().PushAsync(7, [File("src/a.js")], [], [File("src/a.js")], default)).Sentence.Should().Contain("the next push sends the whole folder");
        _store.Recorded.Should().Equal(PocPreviewStates.Unsynced);

        _answer = new PocPreviewSyncAnswer(200, "ok");
        var result = await Sut().PushAsync(7, [File("src/c.js")], [], [File("src/a.js"), File("src/c.js")], default);

        result.Sentence.Should().StartWith("The whole folder (2 file(s)) replaced");
        TarEntries(_posted[^1].Body).Should().Equal(PocPreviewTar.Replace, "src/a.js", "src/c.js");
        _store.Recorded.Should().Equal(PocPreviewStates.Unsynced, PocPreviewStates.Awake);
    }

    [Fact]
    public async Task ASleepingPreview_IsNotPushed()
    {
        _store.Subject = PreviewRig.Subject(PocPreviewStates.Asleep);

        var result = await Sut().PushAsync(7, [File("a")], [], [File("a")], default);

        (result.Pushed, _posted.Count).Should().Be((false, 0));
        result.Sentence.Should().Contain("wake it");
    }

    [Fact]
    public async Task ABodyOverSyncMaxBytes_IsNotSent_AndNamesTheKey()
    {
        var big = new ReferenceSetFile("big.bin", new byte[1_100_000]);

        var result = await Sut(maxBytes: 1_048_576).PushAllAsync(_store.Subject!, [big], default);

        result.Pushed.Should().BeFalse();
        result.Sentence.Should().Contain(PocPreviewConfig.SyncMaxBytesKey);
        _posted.Should().BeEmpty();
    }

    private PocPreviewSync Sut(int maxBytes = 26_214_400)
    {
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadPreviewAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, SecretInput> { [PocPreviewSecretNames.SyncToken] = new("sync-token") }, new Dictionary<string, string>()));
        var transport = new Mock<IPocPreviewSyncTransport>();
        transport.Setup(t => t.PostAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<Uri, string, byte[], CancellationToken>((u, t, b, _) => _posted.Add((u, t, b))).ReturnsAsync(() => _answer);
        return new PocPreviewSync(_store, values.Object, new PocPreviewTar(), transport.Object,
            PreviewRig.Config(c => c.Pocs.Preview.SyncMaxBytes = maxBytes));
    }

    private static ReferenceSetFile File(string path) => new(path, "x"u8.ToArray());

    private static List<string> TarEntries(byte[] body)
    {
        using var reader = new System.Formats.Tar.TarReader(new MemoryStream(body));
        var names = new List<string>();
        while (reader.GetNextEntry() is { } entry) names.Add(entry.Name);
        return names;
    }
}
