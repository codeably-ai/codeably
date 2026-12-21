using System.Text;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a turn opens on the build sandbox of the PoC's template version, its folder written once as
/// files only, the snapshot taken and the preview woken.</summary>
public sealed class PocBuildCheckoutTests
{
    private readonly RecordingBuildSandbox _sandbox = new RecordingBuildSandbox().Answer(s => s.Args?.Contains("/work/poc") == true, "end\n");
    private readonly Mock<IPocBuildSandboxes> _sandboxes = new();
    private readonly Mock<ISandboxFileReader> _files = new();
    private readonly Mock<IPocPreviewWakes> _wakes = new();
    private readonly Mock<IReferenceSetReader> _sets = new();
    private readonly PocBuildTurn _turn = new("conv-1", "ann-person", 7) { Project = new ResolvedProject { Name = "poc-ann" } };

    public PocBuildCheckoutTests()
    {
        _sandboxes.Setup(s => s.GetOrCreateAsync("conv-1", It.IsAny<string>(), It.IsAny<ResolvedProject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new PocBuildSandbox("key", "conv-1", _sandbox), (string?)null));
        _wakes.Setup(w => w.WakeAsync(7, "ann-person", It.IsAny<CancellationToken>())).ReturnsAsync("The preview is waking (run w-1).");
        _sets.Setup(r => r.SetIdsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _sets.Setup(r => r.ImageSetIdsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task Open_AnEmptySandbox_GetsTheFolderAsFilesOnly_OnItsTemplatesDevImage()
    {
        await Checkout().OpenAsync(_turn, CancellationToken.None);

        _sandboxes.Verify(s => s.GetOrCreateAsync("conv-1", "1.2.0", It.IsAny<ResolvedProject>(), It.IsAny<CancellationToken>()));
        var written = _files.Invocations.Where(i => i.Method.Name == nameof(ISandboxFileReader.WriteAsync)).Select(i => (string)i.Arguments[0]).ToList();
        written.Should().Contain(["/work/poc/web/a.ts", "/work/poc/TEMPLATE_VERSION"]).And.NotContain(p => p.Contains("/.git"));
        _turn.Sandbox!.Sandbox.Should().BeSameAs(_sandbox);
    }

    [Fact]
    public async Task Open_AHeldSandboxThatHoldsTheFolder_WritesNothing()
    {
        _files.Setup(f => f.ExistsAsync("/work/poc/.codeably-reference", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Checkout().OpenAsync(_turn, CancellationToken.None);

        _files.Verify(f => f.WriteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Open_WakesThePreview_AndSaysSo()
    {
        (await Checkout().OpenAsync(_turn, CancellationToken.None)).Should().Contain("waking");
        _wakes.Verify(w => w.WakeAsync(7, "ann-person", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Open_BeforeShaping_UsesThePlainTemplate_AndWakesNothing()
    {
        var turn = new PocBuildTurn("conv-1", "ann-person", null) { Project = new ResolvedProject { Name = "poc-ann" } };

        (await Checkout().OpenAsync(turn, CancellationToken.None)).Should().Contain("No PoC yet");
        _sandboxes.Verify(s => s.GetOrCreateAsync("conv-1", new PocTemplateAppFiles().Version(), It.IsAny<ResolvedProject>(), It.IsAny<CancellationToken>()));
        _wakes.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Open_CopiesTheConversationsUploads_UnderWorkUploads_OutsideThePocFolder()
    {
        _sets.Setup(r => r.SetIdsAsync("conv-1", It.IsAny<CancellationToken>())).ReturnsAsync(["set-1"]);
        _sets.Setup(r => r.FilesAsync("conv-1", "set-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ReferenceSetFile("data/cities.csv", Encoding.UTF8.GetBytes("Berlin;15"))]);
        _sets.Setup(r => r.ImageSetIdsAsync("conv-1", It.IsAny<CancellationToken>())).ReturnsAsync(["img-1"]);
        _sets.Setup(r => r.ImageAsync("conv-1", "img-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReferenceImageFile("image/jpeg", Encoding.UTF8.GetBytes("shot")));

        await Checkout().OpenAsync(_turn, CancellationToken.None);

        var written = _files.Invocations.Where(i => i.Method.Name == nameof(ISandboxFileReader.WriteAsync)).Select(i => (string)i.Arguments[0]).ToList();
        written.Should().Contain(["/work/uploads/set-1/data/cities.csv", "/work/uploads/img-1/image.jpg"]);
        _turn.Uploads.Should().BeEquivalentTo(new[]
        {
            new PocBuildUpload("/work/uploads/set-1", false, ["data/cities.csv"]),
            new PocBuildUpload("/work/uploads/img-1", true, ["image.jpg"]),
        });
    }

    [Fact]
    public async Task Open_AnUploadThatCannotBeCopied_IsNamedWithWhy_AndTheTurnGoesOn()
    {
        _sets.Setup(r => r.SetIdsAsync("conv-1", It.IsAny<CancellationToken>())).ReturnsAsync(["set-1"]);
        _sets.Setup(r => r.FilesAsync("conv-1", "set-1", It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("gone"));

        (await Checkout().OpenAsync(_turn, CancellationToken.None)).Should().Contain("waking");
        _turn.Uploads.Should().ContainSingle(u => u.Failure == "gone");
    }

    // 2026-12-10-0bceb: the dev image's packages are linked in, never over a node_modules the folder has.
    // 2026-12-14-666cd: the turn knows the PoC's variables by name and kind.
    [Fact]
    public async Task Open_FillsTheTurnsVariables_ByNameAndKind()
    {
        await Checkout().OpenAsync(_turn, CancellationToken.None);

        _turn.Variables.Should().ContainSingle().Which.Should().Match<PocVariableState>(v => v.Name == "MAPS_API_KEY" && v.Secret);
    }

    [Fact]
    public async Task Open_LinksTheDevImagesPackages_OnlyWhereTheFolderHasNone()
    {
        await Checkout().OpenAsync(_turn, CancellationToken.None);

        var link = _sandbox.Steps.Select(s => s.Args?.LastOrDefault() ?? string.Empty).Single(a => a.Contains("ln -s", StringComparison.Ordinal));
        link.Should().Contain("ln -s /opt/poc-app/node_modules /work/poc/node_modules")
            .And.Contain("[ -e /work/poc/node_modules ] || [ -L /work/poc/node_modules ] ||", "an existing node_modules stays");
    }

    private static readonly IReadOnlyList<PocVariableState> Held = [new PocVariableState("MAPS_API_KEY", true, "ann", DateTimeOffset.UnixEpoch, true)];

    private PocBuildCheckout Checkout()
    {
        var subject = new PocPreviewSubject(new PreviewId(70), 7, "shop", "shop", "main", "poc/main/shop", "pocs/shop", null, PocPreviewStates.Asleep, null, null);
        var branches = new Mock<IPocBranchFiles>();
        branches.Setup(b => b.HeadAsync(It.IsAny<PocBranchRevision>(), It.IsAny<PocArchiveLimits>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PocBranchRead([new ReferenceSetFile("TEMPLATE_VERSION", Encoding.UTF8.GetBytes("1.2.0\n")),
                new ReferenceSetFile("web/a.ts", Encoding.UTF8.GetBytes("export {}"))], "head-1", null, null));
        var readers = Mock.Of<ISandboxFileReaderFactory>(f => f.Create(It.IsAny<ISandbox>()) == _files.Object);
        return new PocBuildCheckout(_sandboxes.Object, Mock.Of<IPocPreviewStore>(p => p.ReadAsync(7, It.IsAny<CancellationToken>()) == Task.FromResult<PocPreviewSubject?>(subject)),
            branches.Object, new PocTemplateAppFiles(), new ReferenceSetMaterialiser(Mock.Of<IReferenceSetReader>(), readers, new SandboxBinaryFileWriter()),
            readers, new PocBuildManifest(), _wakes.Object, new PocsConfigSource(),
            new PocBuildUploads(_sets.Object, new ReferenceSetMaterialiser(_sets.Object, readers, new SandboxBinaryFileWriter()), readers,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PocBuildUploads>.Instance),
            new PocChangeCheck(new PocsConfigSource()), Mock.Of<IPocVariableStates>(v => v.ReadAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())
                == Task.FromResult(Held)), new AgentSmith.Application.Services.Data.NoAssignedConnections());
    }
}
