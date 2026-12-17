using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Sandbox;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.Integration;
using AgentSmith.Tests.Sandbox;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc: a shared source repo for PoC commits — a real bare origin on 'main' seeded with a root README and
/// another person's PoC folder — and a <see cref="PocFolderWrite"/> whose sandboxes are real in-process ones, each
/// optionally wrapped (to push a concurrent commit or refuse a push). Null without git.
/// </summary>
internal sealed class PocGitRig : IAsyncDisposable
{
    // 2026-12-01-9351a: this PoC has the new shape (no person); the other one the shape PoCs created before keep.
    internal const string Folder = "pocs/7-todo";
    internal const string OtherFolder = "pocs/poc-bob/shop";
    internal const string Branch = "poc/main/7-todo";
    internal const string Pipeline = ".github/workflows/poc-build.yml";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "as-933dc-git-" + Guid.NewGuid().ToString("N"));

    internal string Origin => Path.Combine(_root, "origin.git");

    internal List<string> Sandboxes { get; } = [];

    internal Func<ISandbox, ISandbox>? Wrap { get; set; }

    /// <summary>2026-12-17-3524a: the spec of every sandbox opened, and how many were disposed.</summary>
    internal List<SandboxSpec> Specs { get; } = [];

    internal int Disposed { get; private set; }

    internal RepoConnection Repo => new() { Name = "poc-src", Type = RepoType.GitHub, Url = Origin, DefaultBranch = "main" };

    internal static async Task<PocGitRig?> CreateAsync()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return null;
        var rig = new PocGitRig();
        var seed = Path.Combine(rig._root, "seed");
        Directory.CreateDirectory(Path.Combine(seed, OtherFolder));
        await File.WriteAllTextAsync(Path.Combine(seed, "README.md"), "root\n");
        await File.WriteAllTextAsync(Path.Combine(seed, OtherFolder, "app.py"), "print('bob')\n");
        Directory.CreateDirectory(Path.Combine(seed, ".github", "workflows"));
        await File.WriteAllTextAsync(Path.Combine(seed, Pipeline), "# pipeline v1\n");
        await rig.GitAsync(seed, "init", "-q", "-b", "main");
        await rig.CommitAllAsync(seed, "seed");
        await rig.GitAsync(rig._root, "clone", "-q", "--bare", seed, rig.Origin);
        return rig;
    }

    internal PocFolderWrite Writer()
    {
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(TestGitCredentials.Resolver);
        var operations = SeriesDoubles.Git(files);
        return new PocFolderWrite(Sandbox(), new PocSparseCheckout(git, TestGitCredentials.Resolver),
            new PocFolderReplace(git, new ReferenceSetMaterialiser(Mock.Of<IReferenceSetReader>(), files, new SandboxBinaryFileWriter())),
            new PocPipelineRefresh(git), Push(git, operations), operations);
    }

    /// <summary>2026-12-01-d644a: the GitOps checkout over the same origin and sandboxes.</summary>
    internal AgentSmith.Application.Services.Pocs.GitOps.PocGitOpsCheckout GitOps(IGitTokenResolver? credentials = null)
    {
        var tokens = credentials ?? TestGitCredentials.Resolver; // 2026-12-01-d644b: a resolver per auth name proves which token went
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(tokens);
        var operations = new SandboxGitOperations(TestPushers.Plain(), tokens, NullLogger<SandboxGitOperations>.Instance, files,
            new SandboxGitIdentity(NullLogger<SandboxGitIdentity>.Instance));
        return new(Sandbox(), new PocSparseCheckout(git, tokens), git, files, Push(git, operations, tokens), operations);
    }

    /// <summary>2026-12-01-bfd2a: a project's own repo — a second bare origin on 'main' holding main.cs, served for
    /// partial clones — that a transfer copies into.</summary>
    internal async Task<RepoConnection> ProductAsync()
    {
        var seed = Path.Combine(_root, "product-seed");
        Directory.CreateDirectory(seed);
        await File.WriteAllTextAsync(Path.Combine(seed, "main.cs"), "class Product {}\n");
        await GitAsync(seed, "init", "-q", "-b", "main");
        await CommitAllAsync(seed, "product");
        await GitAsync(_root, "clone", "-q", "--bare", seed, Product);
        await GitAsync(_root, "--git-dir", Product, "config", "uploadpack.allowFilter", "true");
        return new RepoConnection { Name = "product", Type = RepoType.GitHub, Url = Product, DefaultBranch = "main" };
    }

    internal string Product => Path.Combine(_root, "product.git");

    internal Task<string> ProductGitAsync(params string[] args) => GitAsync(_root, ["--git-dir", Product, .. args]);

    /// <summary>2026-12-01-bfd2a: the transfer copy over the rig's sandboxes.</summary>
    internal AgentSmith.Application.Services.Pocs.Transfer.PocTransferCopy TransferCopy()
    {
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(TestGitCredentials.Resolver);
        var operations = SeriesDoubles.Git(files);
        return new(Sandbox(), new PocSparseCheckout(git, TestGitCredentials.Resolver), git, Push(git, operations), operations,
            new AgentSmith.Application.Services.Pocs.Transfer.PocTransferFiles(git, files, NullLogger<AgentSmith.Application.Services.Pocs.Transfer.PocTransferFiles>.Instance));
    }

    /// <summary>2026-12-17-5712: the origin served for partial clones over a file:// URL — a plain path makes git ignore
    /// --filter, so the clone would hold every blob and no read could fetch one.</summary>
    internal async Task<RepoConnection> PromisorRepoAsync()
    {
        await OriginAsync("config", "uploadpack.allowFilter", "true");
        return Repo with { Url = new Uri(Origin).AbsoluteUri };
    }

    /// <summary>2026-12-17-5712: the branch read over the rig's sandboxes, its target 'main' sourcing <paramref name="repo"/>.</summary>
    internal AgentSmith.Application.Services.Pocs.Branch.PocBranchFiles BranchFiles(RepoConnection repo)
    {
        var git = new PocGit(TestGitCredentials.Resolver);
        var config = AgentSmith.Tests.Pocs.Preview.PreviewRig.Config(c =>
        {
            c.Pocs.Targets[0].SourceRepo = repo.Name;
            c.Repos[repo.Name] = repo;
        });
        return new(new AgentSmith.Application.Services.Pocs.Branch.PocBranchPlaces(config, new AgentSmith.Application.Services.Pocs.Pipeline.PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            Sandbox(), new AgentSmith.Application.Services.Pocs.Branch.PocBranchCheckout(new PocSparseCheckout(git, TestGitCredentials.Resolver), git),
            new AgentSmith.Application.Services.Pocs.Branch.PocBranchChanges(git), new AgentSmith.Application.Services.Pocs.Branch.PocBranchTree(git),
            new AgentSmith.Application.Services.Pocs.Branch.PocBranchBytes(new AgentSmith.Application.Services.Pocs.Branch.PocBranchSliceScript()));
    }

    /// <summary>2026-12-17-5712: <see cref="Branch"/> cut from main with <paramref name="files"/> (paths under
    /// <see cref="Folder"/>) and, when named, a symbolic link in it; pushed, answering its head.</summary>
    internal async Task<string> PushPocBranchAsync(IReadOnlyDictionary<string, string> files, string? link = null)
    {
        var clone = Path.Combine(_root, "poc-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        await GitAsync(clone, "checkout", "-q", "-b", Branch);
        Directory.CreateDirectory(Path.Combine(clone, Folder));
        foreach (var (name, text) in files)
            await File.WriteAllTextAsync(Path.Combine(clone, Folder, name), text);
        if (link is not null) File.CreateSymbolicLink(Path.Combine(clone, Folder, link), "/etc/passwd");
        await CommitAllAsync(clone, "poc files");
        await GitAsync(clone, "push", "-q", "origin", Branch);
        return await GitAsync(clone, "rev-parse", "HEAD");
    }

    private static PocFolderPush Push(PocGit git, SandboxGitOperations operations, IGitTokenResolver? tokens = null) =>
        new(operations, AgentSmith.Tests.TestSupport.TestPushers.Plain(), git, tokens ?? TestGitCredentials.Resolver);

    // Each sandbox a fresh directory under the rig, optionally wrapped.
    private PocGitSandbox Sandbox()
    {
        var factory = new Mock<ISandboxFactory>();
        factory.Setup(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>())).ReturnsAsync((SandboxSpec spec, CancellationToken _) =>
        {
            Specs.Add(spec);
            var dir = Path.Combine(_root, "sandbox-" + Sandboxes.Count);
            Directory.CreateDirectory(dir);
            Sandboxes.Add(dir);
            ISandbox sandbox = new InProcessSandbox("poc", dir, ownsWorkDir: false, InProcessStepEnvironment.Inherit, NullLogger.Instance);
            return new DisposeCounting(Wrap?.Invoke(sandbox) ?? sandbox, () => Disposed++);
        });
        var specs = new SandboxSpecBuilder(new StubSandboxResourceResolver(), Mock.Of<IAgentImageResolver>(r => r.Resolve(It.IsAny<ResolvedProject>()) == "agent:test"));
        // 2026-12-17-3524a: the in-process sandbox cannot be held, so the keeper hands each operation a sandbox of its own.
        var keeper = new AgentSmith.Application.Services.Pocs.Keeper.PocGitKeeper(
            new HeldSandboxRegister(Mock.Of<ISandboxHeartbeatProbe>(), NullLogger<HeldSandboxRegister>.Instance),
            new AgentSmith.Application.Services.Pocs.Keeper.PocGitKeeperPods(factory.Object, specs,
                new AgentSmith.Application.Services.Pocs.Keeper.NoPocGitKeeperMarks(), TimeProvider.System,
                NullLogger<AgentSmith.Application.Services.Pocs.Keeper.PocGitKeeperPods>.Instance),
            TimeProvider.System, NullLogger<AgentSmith.Application.Services.Pocs.Keeper.PocGitKeeper>.Instance);
        return new PocGitSandbox(factory.Object, specs, Mock.Of<IRunContextAccessor>(r => r.CurrentRunId == "run-1"), keeper,
            new AgentSmith.Application.Services.Pocs.PocsConfigSource());
    }

    /// <summary>2026-12-17-3524a: the branch read over the same origin and sandboxes; the target 'main' names the origin.</summary>
    internal AgentSmith.Application.Services.Pocs.Branch.PocBranchFiles BranchFiles()
    {
        var config = new AgentSmithConfig
        {
            Pocs = new PocsConfig { Targets = [new PocTargetConfig { Name = "main", SourceRepo = "poc-src" }] },
            Repos = new Dictionary<string, RepoConnection> { ["poc-src"] = Repo },
        };
        var source = new AgentSmith.Application.Services.Pocs.PocsConfigSource(
            Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var git = new PocGit(TestGitCredentials.Resolver);
        return new(new AgentSmith.Application.Services.Pocs.Branch.PocBranchPlaces(source,
                new AgentSmith.Application.Services.Pocs.Pipeline.PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            Sandbox(), new AgentSmith.Application.Services.Pocs.Branch.PocBranchCheckout(new PocSparseCheckout(git, TestGitCredentials.Resolver), git),
            new AgentSmith.Application.Services.Pocs.Branch.PocBranchChanges(git), new AgentSmith.Application.Services.Pocs.Branch.PocBranchTree(git),
            new AgentSmith.Application.Services.Pocs.Branch.PocBranchBytes(new AgentSmith.Application.Services.Pocs.Branch.PocBranchSliceScript()));
    }

    /// <summary>2026-12-01-d644a: files written (null: deleted) on main and pushed from a clone of its own.</summary>
    internal async Task PushMainAsync(IReadOnlyDictionary<string, string?> files, string message)
    {
        var clone = Path.Combine(_root, "main-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        foreach (var (path, text) in files)
        {
            var full = Path.Combine(clone, path);
            if (text is null) { File.Delete(full); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, text);
        }
        await CommitAllAsync(clone, message);
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>A commit to <see cref="OtherFolder"/> pushed to the origin from a clone of its own.</summary>
    internal async Task PushOtherFolderAsync(string text)
    {
        var clone = Path.Combine(_root, "other-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, OtherFolder, "app.py"), text);
        await CommitAllAsync(clone, "bob's change");
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>2026-12-01-ebf3a: where the PoC 'todo' of poc-ann on target main commits, the pipeline file carried along.</summary>
    internal static PocSourceSpot Spot => new(Folder, Branch, Pipeline);

    /// <summary>2026-12-01-ebf3a: a commit to the pipeline file on main, as a later Install makes it.</summary>
    internal async Task PushPipelineAsync(string text)
    {
        var clone = Path.Combine(_root, "install-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, Pipeline), text);
        await CommitAllAsync(clone, "install");
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>2026-12-01-ebf3a: someone else's commit onto a PoC branch, pushed from a clone of its own.</summary>
    internal async Task PushToBranchAsync(string branch, string file, string text)
    {
        var clone = Path.Combine(_root, "branch-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", "--branch", branch, Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, file), text);
        await CommitAllAsync(clone, "someone else's change");
        await GitAsync(clone, "push", "-q", "origin", branch);
    }

    internal Task<string> OriginAsync(params string[] args) => GitAsync(_root, ["--git-dir", Origin, .. args]);

    internal async Task CommitAllAsync(string dir, string message)
    {
        await GitAsync(dir, "-c", "user.email=t@example.test", "-c", "user.name=t", "add", "-A");
        await GitAsync(dir, "-c", "user.email=t@example.test", "-c", "user.name=t", "commit", "-q", "-m", message);
    }

    internal async Task<string> GitAsync(string dir, params string[] args)
    {
        await using var sandbox = new InProcessSandbox("git", _root, ownsWorkDir: false, InProcessStepEnvironment.Inherit, NullLogger.Instance);
        var result = await sandbox.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: "git", Args: ["-C", dir, .. args], TimeoutSeconds: 60), null, CancellationToken.None);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.ErrorMessage}");
        return (result.OutputContent ?? string.Empty).Trim();
    }

    private sealed class DisposeCounting(ISandbox inner, Action disposed) : ISandbox
    {
        public string JobId => inner.JobId;

        public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken ct) =>
            inner.RunStepAsync(step, progress, ct);

        public ValueTask DisposeAsync()
        {
            disposed();
            return inner.DisposeAsync();
        }
    }

    public ValueTask DisposeAsync()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return ValueTask.CompletedTask;
    }
}
