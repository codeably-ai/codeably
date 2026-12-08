using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a branch revision's files become a ZIP under one top folder, which the intake strips, so the
/// manifest's paths are the folder's paths in git.</summary>
public sealed class PocFilesZipTests
{
    [Fact]
    public void Build_TheFolderFiles_ReadByTheIntake_KeepTheirPaths()
    {
        var zip = new PocFilesZip().Build([
            new ReferenceSetFile("Dockerfile", PocZips.Text("FROM alpine\nEXPOSE 8080\n")),
            new ReferenceSetFile("src/app.js", PocZips.Text("console.log(1)\n")),
        ]);

        var intake = PocZips.Reader().Intake(zip, new PocArchiveLimits());

        intake.Manifest.Should().NotBeNull(intake.Refusal);
        intake.Manifest!.Files.Keys.Should().BeEquivalentTo("Dockerfile", "src/app.js");
    }
}
