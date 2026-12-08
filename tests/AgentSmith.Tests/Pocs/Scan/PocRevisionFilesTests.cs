using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>2026-12-07-77d3c: a branch revision's files are read from git at its commit and held to its validated
/// manifest; the intake gets them as a ZIP, or the refusal the branch read gave.</summary>
public sealed class PocRevisionFilesTests : IAsyncDisposable
{
    private static readonly ReferenceSetFile Dockerfile = new("Dockerfile", PocZips.Text("FROM alpine\nEXPOSE 8080\n"));
    private readonly PocScanRig _rig = new();

    public ValueTask DisposeAsync() => _rig.DisposeAsync();

    [Fact]
    public async Task ReadAsync_ABranchRevision_ReadsAtItsCommit_AndMatchesTheManifest()
    {
        _rig.Branch.Answer = new PocBranchRead([Dockerfile], "abc1234", null, null);

        var (files, failure) = await _rig.Files().ReadAsync(Subject(Manifest(Dockerfile)), default);

        failure.Should().BeNull();
        files.Should().ContainSingle().Which.Path.Should().Be("Dockerfile");
        _rig.Branch.Asked.Should().ContainSingle().Which.Revision.CommitSha.Should().Be("abc1234");
    }

    [Fact]
    public async Task ReadAsync_ACommitThatNoLongerMatches_FailsNamingThePath()
    {
        _rig.Branch.Answer = new PocBranchRead([new ReferenceSetFile("Dockerfile", PocZips.Text("FROM debian\n"))], "abc1234", null, null);

        var (_, failure) = await _rig.Files().ReadAsync(Subject(Manifest(Dockerfile)), default);

        failure.Should().Contain("'Dockerfile'").And.Contain("sha256");
    }

    [Fact]
    public async Task ArchiveAsync_ABranchRevision_IsTheZipOfItsFiles_OrItsRefusal()
    {
        _rig.Branch.Answer = new PocBranchRead([Dockerfile], "abc1234", null, null);
        var read = await _rig.Files().ArchiveAsync(Intake(), default);
        _rig.Branch.Answer = PocBranchRead.Refused(new PocRuleRefusal(PocArchiveChecks.Bounds, "too large"));
        var refused = await _rig.Files().ArchiveAsync(Intake(), default);

        (read.CommitSha, read.Refusal).Should().Be(("abc1234", null));
        PocZips.Reader().Intake(read.Zip!, new PocArchiveLimits()).Manifest!.Files.Keys.Should().Equal("Dockerfile");
        refused.Zip.Should().BeNull();
        refused.Refusal!.Reason.Should().Be("too large");
    }

    private static string Manifest(ReferenceSetFile file) =>
        PocZips.Reader().Intake(new PocFilesZip().Build([file]), new PocArchiveLimits()).Manifest!.ToJson();

    private static PocScanSubject Subject(string manifest) =>
        new(7, "shop", PocStates.Ready, "pocs/shop", 2, PocRevisionStates.Validated, 2, "", "", manifest, null, null, "abc1234")
        { Source = PocRevisionSources.Branch, Target = "main", Branch = "poc/main/shop" };

    private static PocIntakeSubject Intake() =>
        new(7, "shop", PocStates.Ready, 2, PocRevisionStates.Admitted, "", "") { Source = PocRevisionSources.Branch, Target = "main", Folder = "pocs/shop", Branch = "poc/main/shop" };
}
