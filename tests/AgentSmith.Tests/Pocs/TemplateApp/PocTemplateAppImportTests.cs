using System.IO.Compression;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Scan;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.Pocs.Scan;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocZips;

namespace AgentSmith.Tests.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: the downloaded template app, zipped unchanged, passes the existing ZIP chain — the
/// intake (layout, kinds, bounds, forbidden names, Dockerfile, binaries) and the code scan's pattern rules — with
/// Dockerfile.dev and the devserver in it.</summary>
public sealed class PocTemplateAppImportTests : IDisposable
{
    private readonly PocTemplateAppFiles _files = new();
    private readonly PocTemplateAppZip _zip = new();
    private readonly PocPatternsDirectory _patterns = Patterns();

    [Fact]
    public void Intake_TheTemplateZip_IsAdmittedWithEveryFileAtTheRoot()
    {
        var zip = _zip.Zip(_files.Files(null));

        var intake = Reader().Intake(zip, new PocArchiveLimits());

        intake.Refusal.Should().BeNull();
        intake.Dockerfile!.Port.Should().Be(8080);
        intake.Manifest!.Files.Keys.Should().Contain(["Dockerfile", "Dockerfile.dev", "package-lock.json", "devserver/src/sync.js"]);
        intake.Manifest.Files.Should().HaveCount(_files.Files(null).Count);
    }

    [Fact]
    public void Zip_PutsEveryFileUnderOneTopFolder()
    {
        using var archive = new ZipArchive(new MemoryStream(_zip.Zip(_files.Files(null))), ZipArchiveMode.Read);

        archive.Entries.Should().OnlyContain(e => e.FullName.StartsWith(PocTemplateAppZip.TopFolder + "/"));
        _zip.FileName("1.2.3").Should().Be("poc-app-1.2.3.zip");
    }

    [Fact]
    public void CodeScan_TheTemplateFiles_HaveNoBlockingFinding()
    {
        var files = _files.Files(null).Select(f => new ReferenceSetFile(f.Path, f.Bytes)).ToList();
        var rules = new PocBlockRules(new PocSecretRule(new PocFindingIds()), new PocVulnerabilityRule(new PocFindingIds()), new PocFindingIds());

        var scan = _patterns.Scan().Scan(files);
        var verdict = rules.Decide(scan.Hits, [], scan.Notes, new PocScanConfig());

        scan.Failure.Should().BeNull();
        verdict.Blocks.Should().BeEmpty();
    }

    // The real pattern catalog where the tests find one, the copies of PocPatternsDirectory otherwise.
    private static PocPatternsDirectory Patterns()
    {
        if (TestPatternsDirectory.Resolve() is not { } real) return new PocPatternsDirectory();
        var catalogs = Directory.GetFiles(real, "*.yaml").ToDictionary(Path.GetFileNameWithoutExtension, File.ReadAllText);
        return new PocPatternsDirectory(catalogs["secrets"],
            [.. catalogs.Where(c => c.Key != "secrets").Select(c => (c.Key, c.Value))]);
    }

    public void Dispose() => _patterns.Dispose();
}
