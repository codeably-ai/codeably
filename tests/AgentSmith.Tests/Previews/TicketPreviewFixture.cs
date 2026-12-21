using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Server.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace AgentSmith.Tests.Previews;

/// <summary>
/// 2026-12-20-7534j: the PoCs server of <see cref="PocImportFixture"/> with a project <see cref="Project"/> whose preview
/// block runs on the target 'main' and reads the repository 'web-src'; its host knows every branch but
/// <see cref="MissingBranch"/>.
/// </summary>
public sealed class TicketPreviewFixture : PocImportFixture
{
    public const string Project = "web";
    public const string MissingBranch = "codeably/missing";

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        var projects = ProjectScopeUnderTest.Configured("poc-ann", "poc-bob").Projects.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        projects[Project] = new ResolvedProject
        {
            Name = Project, Repos = [new RepoConnection { Name = "web-src" }], Preview = new ProjectPreviewConfig { Target = "main", Repo = "web-src" },
        };
        services.RemoveAll<IConfigurationLoader>();
        services.AddSingleton<IConfigurationLoader>(new ProjectScopeUnderTest.FixedLoader(new AgentSmithConfig { Projects = projects, Pocs = Pocs }));
        services.RemoveAll<ISourceProviderFactory>();
        services.AddSingleton(Sources());
    };

    private static ISourceProviderFactory Sources()
    {
        var host = new Mock<ISourceProvider>();
        host.As<IBranchHeadReader>().Setup(h => h.GetBranchHeadAsync(It.IsAny<BranchName>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BranchName branch, CancellationToken _) => branch.Value == MissingBranch ? null : "abc123");
        return Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == host.Object);
    }
}
