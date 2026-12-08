using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Server.Services.Sandbox;
using AgentSmith.Tests.Sandbox;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a PoC conversation's build sandbox — only on a dev image dev-images.json records, labelled with
/// the conversation and credential-free, reused across turns, and spared by the reapers while the preview is active.</summary>
public sealed class PocBuildSandboxesTests
{
    private readonly Mock<ISandboxFactory> _factory = new();
    private readonly Mock<IHeldSandboxRegister> _held = new();
    private readonly RecordingBuildSandbox _created = new();
    private SandboxSpec? _spec;

    public PocBuildSandboxesTests() =>
        _factory.Setup(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>()))
            .Callback<SandboxSpec, CancellationToken>((spec, _) => _spec = spec).ReturnsAsync(_created);

    [Fact]
    public async Task GetOrCreate_AVersionWithoutARecordedDevImage_IsRefused_AndCreatesNothing()
    {
        var (sandbox, refusal) = await Sandboxes().GetOrCreateAsync("conv-1", "9.9.9", new ResolvedProject { Name = "poc-ann" }, CancellationToken.None);

        sandbox.Should().BeNull();
        refusal.Should().Contain("9.9.9").And.Contain("dev-images.json");
        _factory.Verify(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetOrCreate_NoneHeld_CreatesOnTheRecordedImage_LabelledAndWithoutCredentials()
    {
        var (sandbox, _) = await Sandboxes().GetOrCreateAsync("conv-1", "1.2.0", new ResolvedProject { Name = "poc-ann" }, CancellationToken.None);

        sandbox!.Sandbox.Should().BeSameAs(_created);
        _spec!.ToolchainImage.Should().Be("registry.test/poc-template-dev@sha256:abc");
        (_spec.ConversationId, _spec.NoPackageCaches, _spec.Secrets).Should().Be(("conv-1", true, ResolvedSandboxSecrets.Empty));
    }

    [Fact]
    public async Task GetOrCreate_AHeldSandbox_IsTakenBack_AndKeepHoldsItAgain()
    {
        var held = new RecordingBuildSandbox();
        _held.Setup(h => h.TakeAsync(HeldSandbox.KeyFor("conv-1", PocBuildSandboxes.HoldName, "1.2.0"), It.IsAny<CancellationToken>())).ReturnsAsync(held);
        var sandboxes = Sandboxes();

        var (sandbox, _) = await sandboxes.GetOrCreateAsync("conv-1", "1.2.0", new ResolvedProject { Name = "poc-ann" }, CancellationToken.None);
        await sandboxes.KeepAsync(sandbox!);

        sandbox!.Sandbox.Should().BeSameAs(held);
        _factory.Verify(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>()), Times.Never);
        _held.Verify(h => h.Hold(It.Is<HeldSandbox>(x => x.ConversationId == "conv-1" && x.Sandbox == held)));
    }

    [Fact]
    public async Task Reaper_SparesAPocConversation_OnlyWhileItsPreviewIsActive()
    {
        var chats = new Mock<IPocChatStore>();
        chats.Setup(c => c.PreviewActiveAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(["active"]);
        var reader = new HeldConversationReader(SandboxHoldRailDoubles.Resolver(new SandboxHoldRailDoubles.CountingConfigLoader(new AgentSmithConfig())),
            new SandboxHoldRailDoubles.StubConversations(), chats.Object, new PocsConfigSource(), SandboxHoldRailDoubles.Clock,
            NullLogger<HeldConversationReader>.Instance);

        var held = await reader.ReadAsync([Candidate("active"), Candidate("idle")], CancellationToken.None);

        (held.IsHeld("active"), held.IsHeld("idle")).Should().Be((true, false));
        var since = SandboxHoldRailDoubles.Now - TimeSpan.FromSeconds(new PocPreviewConfig().IdleSeconds);
        chats.Verify(c => c.PreviewActiveAsync(It.IsAny<IReadOnlyCollection<string>>(), since.UtcTicks, It.IsAny<CancellationToken>()));
    }

    private static SandboxReapCandidate Candidate(string conversation) =>
        new($"c-{conversation}", $"job-{conversation}", "run-1", conversation, TimeSpan.FromHours(1));

    private PocBuildSandboxes Sandboxes() => new(_factory.Object,
        new SandboxSpecBuilder(new StubSandboxResourceResolver(), Mock.Of<AgentSmith.Application.Services.Sandbox.IAgentImageResolver>(r => r.Resolve(It.IsAny<ResolvedProject>()) == "agent:test")),
        _held.Object, PocTemplateDevImages.Given("registry.test/poc-template-dev", new Dictionary<string, string> { ["1.2.0"] = "sha256:abc" }),
        Mock.Of<IRunContextAccessor>());
}
