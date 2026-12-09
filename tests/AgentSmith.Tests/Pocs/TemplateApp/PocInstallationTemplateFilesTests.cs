using System.Text;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.TemplateApp;

/// <summary>2026-12-09-06d8: an uploaded PoC template is read through the PoC intake — refused without a root Dockerfile,
/// its top folder stripped, and DESIGN.md the installation's theme.design_md when one is set, added when it carries none.</summary>
public sealed class PocInstallationTemplateFilesTests
{
    private readonly PocInstallationTemplateFiles _template = new(PocZips.Reader());

    [Fact]
    public void Read_AZipWithoutARootDockerfile_IsRefusedWithTheIntakesSentence()
    {
        var zip = PocZips.Zip(("app/app.py", PocZips.Text("print('hi')\n")));

        var (files, refusal) = _template.Read(zip, new PocArchiveLimits(), theme: null);

        files.Should().BeNull();
        refusal.Should().Contain("Dockerfile");
    }

    [Fact]
    public void Read_NoTheme_KeepsTheFilesWithTheTopFolderStripped()
    {
        var zip = PocZips.App(("app/DESIGN.md", PocZips.Text("# ours\n")));

        var (files, refusal) = _template.Read(zip, new PocArchiveLimits(), theme: null);

        refusal.Should().BeNull();
        files!.Select(f => f.Path).Should().BeEquivalentTo("DESIGN.md", "Dockerfile", "app.py");
        Encoding.UTF8.GetString(files!.Single(f => f.Path == "DESIGN.md").Bytes).Should().Be("# ours\n");
    }

    [Fact]
    public void Read_WithATheme_ReplacesDesignMd()
    {
        var zip = PocZips.App(("app/DESIGN.md", PocZips.Text("# ours\n")));

        var (files, _) = _template.Read(zip, new PocArchiveLimits(), new ThemeConfig { DesignMd = "# installation\n" });

        files!.Where(f => f.Path == "DESIGN.md").Should().ContainSingle()
            .Which.Bytes.Should().Equal(Encoding.UTF8.GetBytes("# installation\n"));
    }

    [Fact]
    public void Read_WithATheme_AddsDesignMdWhenTheTemplateHasNone()
    {
        var (files, _) = _template.Read(PocZips.App(), new PocArchiveLimits(), new ThemeConfig { DesignMd = "# installation\n" });

        files!.Select(f => f.Path).Should().Equal("DESIGN.md", "Dockerfile", "app.py");
    }

    [Fact]
    public void WithDesign_AnInactiveTheme_ChangesNothing()
    {
        IReadOnlyList<PocTemplateAppFile> files = [new("Dockerfile", PocZips.Text("FROM x\n"))];

        PocTemplateAppFiles.WithDesign(files, new ThemeConfig()).Should().BeSameAs(files);
    }
}
