using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.Sandbox;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>2026-12-17-3524a: a keeper over a factory of <see cref="FakeKeptPod"/>s, a real held-sandbox register whose
/// heartbeat a test switches off, and the spec of every pod spawned.</summary>
internal sealed class PocGitKeeperRig
{
    private readonly Mock<ISandboxFactory> _factory = new();

    internal PocGitKeeperRig(SandboxSpecBuilder? specs = null)
    {
        _factory.Setup(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>()))
            .Returns(async (SandboxSpec spec, CancellationToken _) =>
            {
                await (Gate?.Task ?? Task.CompletedTask);
                var pod = new FakeKeptPod("job-" + Pods.Count);
                lock (Pods) { Pods.Add(pod); Specs.Add(spec); }
                return pod;
            });
        Mock.Get(Heartbeat).Setup(h => h.IsAliveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => Alive);
        Register = new HeldSandboxRegister(Heartbeat, NullLogger<HeldSandboxRegister>.Instance);
        Keeper = new PocGitKeeper(Register, Pods_(specs ?? SpecBuilder()), TimeProvider.System, NullLogger<PocGitKeeper>.Instance);
    }

    internal ISandboxHeartbeatProbe Heartbeat { get; } = Mock.Of<ISandboxHeartbeatProbe>();

    internal bool Alive { get; set; } = true;

    internal TaskCompletionSource? Gate { get; set; }

    internal List<FakeKeptPod> Pods { get; } = [];

    internal List<SandboxSpec> Specs { get; } = [];

    internal HeldSandboxRegister Register { get; }

    internal PocGitKeeper Keeper { get; }

    internal ISandboxFactory Factory => _factory.Object;

    /// <summary>2026-12-17-3524c: <paramref name="chain"/> lets a test read what the image chain logs.</summary>
    internal static SandboxSpecBuilder SpecBuilder(SandboxImageChain? chain = null) =>
        new(new StubSandboxResourceResolver(), Mock.Of<IAgentImageResolver>(r => r.Resolve(It.IsAny<ResolvedProject>()) == "agent:test"),
            imageChain: chain);

    private PocGitKeeperPods Pods_(SandboxSpecBuilder specs) =>
        new(_factory.Object, specs, new NoPocGitKeeperMarks(), TimeProvider.System, NullLogger<PocGitKeeperPods>.Instance);
}
