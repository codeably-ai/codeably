using System.Text;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>
/// 2026-12-17-3524a, characterised before the keeper: each of the four PoC git callers opens ONE sandbox per operation —
/// a project with sandbox settings of its own on its own image, with no secrets and no package caches — and disposes it.
/// </summary>
public sealed class PocGitSandboxCallersTests
{
    private static readonly ResolvedProject OwnImage = new() { Name = "poc-ann", Sandbox = new SandboxConfig { ToolchainImage = "custom/git:1" } };

    [Fact]
    public async Task PocFolderWrite_Today_OpensAndDisposesOneSandbox()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;

        await rig.Writer().WriteAsync(OwnImage, rig.Repo, PocGitRig.Spot, [File("app.py", "print(1)")], "r1", default);

        OneOpenedAndDisposed(rig, 0, "custom/git:1");
    }

    [Fact]
    public async Task PocTransferCopy_Today_OpensAndDisposesOneSandbox()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var sha = await rig.Writer().WriteAsync(OwnImage, rig.Repo, PocGitRig.Spot, [File("app.py", "print(1)")], "r1", default);
        var product = await rig.ProductAsync();

        await rig.TransferCopy().CopyAsync(OwnImage, new(rig.Repo, sha, PocGitRig.Folder), product, PocTransferSpot.Of(7, "todo"), "copy", default);

        OneOpenedAndDisposed(rig, 1, "custom/git:1");
    }

    [Fact]
    public async Task PocGitOpsCheckout_Today_OpensAndDisposesOneSandbox()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;

        await using (await rig.GitOps().OpenAsync(rig.Repo, new PocTargetConfig { Name = "main" }, ["README.md"], default)) { }

        OneOpenedAndDisposed(rig, 0, image: null);
    }

    [Fact]
    public async Task PocBranchFiles_Today_OpensAndDisposesOneSandbox()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        await rig.Writer().WriteAsync(OwnImage, rig.Repo, PocGitRig.Spot, [File("app.py", "print(1)")], "r1", default);

        var read = await rig.BranchFiles().HeadAsync(new PocBranchRevision("main", PocGitRig.Branch, PocGitRig.Folder, null, null), new PocArchiveLimits(), default);

        read.Failure.Should().BeNull();
        OneOpenedAndDisposed(rig, 1, image: null);
    }

    private static void OneOpenedAndDisposed(PocGitRig rig, int before, string? image)
    {
        rig.Specs.Should().HaveCount(before + 1, "one sandbox per operation");
        rig.Disposed.Should().Be(before + 1, "the operation disposes its sandbox");
        var spec = rig.Specs[^1];
        if (image is not null) spec.ToolchainImage.Should().Be(image, "a project's own sandbox settings decide its image");
        spec.Secrets.Should().Be(ResolvedSandboxSecrets.Empty);
        spec.NoPackageCaches.Should().BeTrue();
    }

    private static ReferenceSetFile File(string path, string text) => new(path, Encoding.UTF8.GetBytes(text));
}
