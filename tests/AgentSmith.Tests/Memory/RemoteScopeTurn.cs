using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Memory;
using AgentSmith.Application.Services.Repositories;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.Sandbox;
using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Memory;

/// <summary>
/// 2026-12-07-023db: a design turn's repositories as the turn seeds them — lazy source scopes over a stub sandbox
/// factory that counts every spawn — with a host API per repository that serves .codeably/memory remotely, and a
/// sandbox reader per scope for a scope that is read in its sandbox.
/// </summary>
internal sealed class RemoteScopeTurn
{
    public const string Root = "/work";
    private const string MemoryDir = ".codeably/memory";

    private readonly Dictionary<string, ISandbox> _sandboxes = new(StringComparer.Ordinal);
    private readonly List<RepoConnection> _repos = [];
    private readonly Dictionary<ISandbox, InMemorySandboxFileReader> _readers = new();

    public StubSandboxFactory Spawner { get; } = new();
    public Dictionary<string, Dictionary<string, string>> Remote { get; } = new(StringComparer.Ordinal);
    public List<string> RemoteCalls { get; } = [];
    public Func<string, Task>? BeforeList { get; set; }
    public PipelineContext Pipeline { get; } = new();

    public SourceScopeSandbox Add(string name, string? revision = null)
    {
        var repo = new RepoConnection { Name = name, Type = RepoType.GitHub, Url = $"https://stub.test/{name}" };
        var scope = Scope(repo, revision);
        _repos.Add(repo);
        _sandboxes[name] = scope;
        Remote[name] = new Dictionary<string, string>(StringComparer.Ordinal);
        Pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes, new Dictionary<string, ISandbox>(_sandboxes));
        Pipeline.Set<IReadOnlyDictionary<string, string>>(
            ContextKeys.SandboxRepos, _sandboxes.Keys.ToDictionary(k => k, k => k, StringComparer.Ordinal));
        Pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, [.. _repos]);
        return scope;
    }

    public void SeedRemote(string repo, MemoryEntry entry) =>
        Remote[repo][entry.Name + ".md"] = MemoryEntrySerializer.Serialize(entry);

    /// <summary>A scope seeded here is read from memory; every other one through the real sandbox reader, whose
    /// first step would open the scope — so a recall that read it in its sandbox shows up as a spawn.</summary>
    public Task SeedSandboxAsync(string repo, MemoryEntry entry)
    {
        var reader = new InMemorySandboxFileReader();
        _readers[_sandboxes[repo]] = reader;
        return new FileMemoryStore(reader, Root).UpsertAsync(entry, CancellationToken.None);
    }

    public IRunRepositories Repositories()
    {
        var readers = new Mock<ISandboxFileReaderFactory>();
        readers.Setup(f => f.Create(It.IsAny<ISandbox>())).Returns<ISandbox>(s =>
            _readers.TryGetValue(s, out var seeded) ? seeded : new SandboxFileReaderFactory().Create(s));
        return new RunRepositoriesFactory(new SandboxTargets(), readers.Object,
            new SandboxWorkingTreeReader(NullLogger<SandboxWorkingTreeReader>.Instance)).For(Pipeline);
    }

    public MemorySources Sources() =>
        new(new NullProjectMemoryRepository(), new MemoryRepositoryKey(), Providers());

    public MemoryRecallToolHost Recall() =>
        new(Repositories(), Root, MemoryStandings.Reader(), Pipeline, null, Sources());

    private ISourceProviderFactory Providers()
    {
        var factory = new Mock<ISourceProviderFactory>();
        factory.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns<RepoConnection>(r => Provider(r.Name));
        return factory.Object;
    }

    private ISourceProvider Provider(string name)
    {
        var provider = new Mock<ISourceProvider>();
        provider.Setup(p => p.ListDirectoryAsync(MemoryDir, It.IsAny<CancellationToken>()))
            .Returns<string, CancellationToken>(async (_, _) =>
            {
                lock (RemoteCalls) RemoteCalls.Add($"list {name}");
                if (BeforeList is not null) await BeforeList(name);
                return [.. Remote[name].Keys];
            });
        provider.Setup(p => p.TryReadFileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns<string, CancellationToken>((path, _) => Task.FromResult(
                Remote[name].GetValueOrDefault(Path.GetFileName(path))));
        return provider.Object;
    }

    private SourceScopeSandbox Scope(RepoConnection repo, string? revision)
    {
        var specBuilder = new SandboxSpecBuilder(new StubSandboxResourceResolver(),
            Mock.Of<IAgentImageResolver>(r => r.Resolve(It.IsAny<ResolvedProject>()) == "agent:test"));
        var runContext = new Mock<IRunContextAccessor>();
        runContext.SetupGet(r => r.CurrentRunId).Returns("run-1");
        return new SourceScopeSandbox(new ResolvedProject { Name = "p" }, repo, revision, hold: null,
            new SourceScopeOpener(new SourceScopeMaterialiser(new SourceScopeRefresh(), TestSupport.TestGitCredentials.Resolver),
                Spawner, specBuilder, runContext.Object),
            new AsyncLocalSourceScopeObserverAccessor(), NullLogger<SourceScopeSandbox>.Instance);
    }
}
