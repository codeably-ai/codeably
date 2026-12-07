using AgentSmith.Application.Services.Repositories;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Memory;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Memory;

/// <summary>2026-11-10-fcd7a: one place a run's memories live, by the label a tool and a citation name it with.</summary>
public sealed record MemorySource(string Label, string LedgerKey, IMemoryStore Store)
{
    public bool IsProject => Label == ProjectMemorySource.Label;
}

/// <summary>
/// 2026-11-10-fcd7a: every memory source of a run — the project's store first, under '@project', when the
/// project has a config row, then each of the run's repositories under its own name.
/// <para>2026-12-07-023db: a repository's store is one <see cref="FileMemoryStore"/> whichever reader serves it — see
/// <see cref="RepositoryStore"/>.</para>
/// </summary>
public sealed class MemorySources(
    IProjectMemoryRepository projects, MemoryRepositoryKey keys, ISourceProviderFactory? providers = null)
{
    /// <summary>2026-11-10-fcd7c: whether this composition keeps project memory at all (the CLI does not).</summary>
    public bool HasProjectStore => projects.IsAvailable;

    public async Task<IReadOnlyList<MemorySource>> OfAsync(
        PipelineContext pipeline, IRunRepositories repositories, string repoRoot, ILogger? logger, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(repositories);
        var sources = new List<MemorySource>();
        if (await ProjectAsync(pipeline, ct) is { } project) sources.Add(project);
        foreach (var name in repositories.Names())
            if (RepositoryStore(pipeline, repositories, repoRoot, name, logger) is { } store)
                sources.Add(new MemorySource(name, keys.Of(pipeline, name), store));
        return sources;
    }

    /// <summary>
    /// 2026-12-07-023db: one repository's memory store, read where nothing has to be opened for it. A source scope not
    /// yet opened and naming no revision is read through the host's API at the remote's default branch — the ref that
    /// scope would clone, and the read the design turn's grounding already makes — so asking for memories never spawns
    /// and clones a sandbox. Every other repository, an opened scope included, is read in its sandbox as before.
    /// Null when the run has no such repository.
    /// </summary>
    public IMemoryStore? RepositoryStore(
        PipelineContext pipeline, IRunRepositories repositories, string repoRoot, string name, ILogger? logger)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(repositories);
        if (repositories.SandboxOf(name) is ISourceScopeSandbox { IsMaterialized: false } scope
            && string.IsNullOrWhiteSpace(scope.Revision) && RemoteFiles(pipeline, name, logger) is { } remote)
            return new FileMemoryStore(remote, string.Empty, logger);
        return repositories.FilesOf(name) is { } files ? new FileMemoryStore(files, repoRoot, logger) : null;
    }

    // A provider that cannot be built leaves the sandbox read, which is slower and answers the same.
    private BranchFiles? RemoteFiles(PipelineContext pipeline, string name, ILogger? logger)
    {
        if (providers is null || Connection(pipeline, name) is not { HasLocation: true } repo) return null;
        try
        {
            return new BranchFiles(providers.Create(repo));
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Memories of {Repository} are read in its sandbox: no host read for it", name);
            return null;
        }
    }

    private static RepoConnection? Connection(PipelineContext pipeline, string name) =>
        pipeline.TryGet<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, out var repos)
            ? repos?.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.Ordinal))
            : null;

    /// <summary>The project's source, or null when the run names no project or the project has no config row.</summary>
    public async Task<MemorySource?> ProjectAsync(PipelineContext pipeline, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        if (!pipeline.TryGet<string>(ContextKeys.ProjectName, out var name) || string.IsNullOrWhiteSpace(name)) return null;
        return await projects.ResolveProjectAsync(name, ct) is { } id
            ? new MemorySource(ProjectMemorySource.Label, keys.OfProject(id), new ProjectMemoryStore(projects, id))
            : null;
    }
}
