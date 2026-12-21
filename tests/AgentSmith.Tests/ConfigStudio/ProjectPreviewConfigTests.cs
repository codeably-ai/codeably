using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>2026-12-20-7534j: a project's preview block — validated, resolved to the repository it names (the first when
/// unnamed), dropped as an advisory finding when wrong, carried through the studio both ways, cleared by an empty target.</summary>
public sealed class ProjectPreviewConfigTests
{
    [Fact]
    public void Problems_EmptyTargetForeignRepoAndAnEscapingFolder_AreEachNamed()
    {
        var problems = new ProjectPreviewConfig { Target = " ", Repo = "other", Folder = "../up" }.Problems("web", ["web-src"]);

        problems.Should().HaveCount(3);
        problems.Should().Contain(p => p.Contains("preview.target")).And.Contain(p => p.Contains("'other'")).And.Contain(p => p.Contains("'../up'"));
        new ProjectPreviewConfig { Target = "main", Folder = "/apps/web/" }.Problems("web", ["web-src"]).Should().BeEmpty();
    }

    [Fact]
    public void RepoOf_Unnamed_IsTheFirst()
    {
        new ProjectPreviewConfig { Target = "main" }.RepoOf(["a", "b"]).Should().Be("a");
        new ProjectPreviewConfig { Target = "main", Repo = " b " }.RepoOf(["a", "b"]).Should().Be("b");
        new ProjectPreviewConfig { Folder = "/apps/web/" }.FolderPath.Should().Be("apps/web");
    }

    [Fact]
    public void Resolve_ASoundBlock_NamesTheResolvedRepository_AndTrimsTheFolder()
    {
        var findings = new List<StartupFinding>();
        var raw = new RawProjectEntry { Repos = [new RawRepoRef("gh/web")], Preview = new ProjectPreviewConfig { Target = " main ", Folder = "/app/" } };

        var resolved = ProjectPreviewResolver.Resolve("web", raw, _ => "web-src", findings);

        findings.Should().BeEmpty();
        (resolved!.Target, resolved.Repo, resolved.Folder).Should().Be(("main", "web-src", "app"));
    }

    [Fact]
    public void Resolve_ABadBlock_IsAnAdvisoryFinding_AndDropped()
    {
        var findings = new List<StartupFinding>();
        var raw = new RawProjectEntry { Repos = [new RawRepoRef("gh/web")], Preview = new ProjectPreviewConfig { Target = "main", Repo = "nope" } };

        ProjectPreviewResolver.Resolve("web", raw, _ => "web-src", findings).Should().BeNull();
        findings.Should().ContainSingle().Which.Severity.Should().Be(StartupFindingSeverity.Advisory);
    }

    [Fact]
    public void Studio_TheBlock_RoundTrips_AndAnEmptyTargetClearsIt()
    {
        var entity = new ProjectEntity("web", "claude", "issues", ["gh/web"], null, [],
            Preview: new ProjectPreviewConfig { Target = " main ", Folder = "app" });

        var stored = RawProjectPatch.Apply(entity, new RawProjectEntry { Repos = [new RawRepoRef("gh/web")] });
        ProjectEntityMapping.ToProject("web", stored).Preview.Should().Be(new ProjectPreviewConfig { Target = "main", Folder = "app" });

        RawProjectPatch.Apply(entity with { Preview = new ProjectPreviewConfig() }, stored).Preview.Should().BeNull();
    }

    [Fact]
    public void SecretScope_Preview_ParsesBack()
    {
        var scope = SecretScope.Preview(71);

        (scope.Text, scope.Kind, SecretScope.Parse(scope.Text)).Should().Be(("preview:71", SecretScopeKind.Preview, scope));
    }

    [Fact]
    public void PocPreviewConfig_AProjectBoundBelowOne_IsAProblemNamingTheKey()
    {
        new PocPreviewConfig { MaxAwakePerProject = 0 }.Problems().Should().Contain(p => p.Contains(PocPreviewConfig.MaxAwakePerProjectKey));
        new PocPreviewConfig().MaxAwakePerProject.Should().Be(2);
    }
}
