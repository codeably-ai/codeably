using System.Text;
using AgentSmith.Application.Services.Archives;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: the embedded template app — its tree with the lockfile and both Dockerfiles, a root
/// Dockerfile the import rules accept, and DESIGN.md taken from theme.design_md when the installation has one.</summary>
public sealed class PocTemplateAppFilesTests
{
    private readonly PocTemplateAppFiles _files = new();

    [Fact]
    public void Files_NoTheme_CarryTheTreeWithItsLockfile_AndNothingALocalBuildLeaves()
    {
        var paths = _files.Files(null).Select(f => f.Path).ToList();

        paths.Should().Contain(["Dockerfile", "Dockerfile.dev", "DESIGN.md", "CLAUDE.md", "TEMPLATE_VERSION", "package.json",
            "package-lock.json", "web/package.json", "web/src/store.ts", "api/src/main.ts", "api/src/health.controller.ts",
            "devserver/src/sync.js", ".gitignore"]);
        paths.Should().NotContain(p => p.Contains("node_modules/") || p.Contains("/dist/") || p.EndsWith("tokens.css"));
        paths.Should().OnlyContain(p => !p.Contains('\\'));
    }

    [Fact]
    public void Files_TheRootDockerfile_PassesDockerfileRules_OnPort8080AsANumericUser()
    {
        var rules = new ServiceCollection().AddArchiveRules().BuildServiceProvider().GetRequiredService<DockerfileRules>();
        var dockerfile = _files.Files(null).Single(f => f.Path == DockerfileRules.FileName);

        var check = rules.Check(dockerfile.Bytes, new PocArchiveLimits());

        check.Refusal.Should().BeNull();
        check.Dockerfile!.Port.Should().Be(8080);
        Encoding.UTF8.GetString(dockerfile.Bytes).Should().Contain("USER 10001").And.NotContain("devserver/src");
    }

    [Fact]
    public void Files_AThemeWithADesignMd_ReplacesDesignMd_AndNothingElse()
    {
        var theme = new ThemeConfig { DesignMd = "---\ncolors:\n  app-brand: \"#123456\"\n---\n" };

        var themed = _files.Files(theme);

        Encoding.UTF8.GetString(themed.Single(f => f.Path == PocTemplateAppFiles.DesignFile).Bytes).Should().Be(theme.DesignMd);
        themed.Where(f => f.Path != PocTemplateAppFiles.DesignFile).Should().BeEquivalentTo(
            _files.Files(null).Where(f => f.Path != PocTemplateAppFiles.DesignFile));
    }

    [Fact]
    public void Files_AnEmptyTheme_KeepsTheNeutralDesignMd()
    {
        var design = _files.Files(new ThemeConfig()).Single(f => f.Path == PocTemplateAppFiles.DesignFile);

        Encoding.UTF8.GetString(design.Bytes).Should().Contain("app-ground: \"#0f0f10\"");
    }

    [Fact]
    public void Version_ReadsTemplateVersion()
    {
        _files.Version().Should().MatchRegex(@"^\d+\.\d+\.\d+$");
    }
}
