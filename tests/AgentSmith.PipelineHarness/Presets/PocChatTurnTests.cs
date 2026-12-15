using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-07-77d3f: one PoC conversation turn through the REAL server composition with a stubbed LLM. The turn runner
/// sends a PoC conversation to preset poc-build; with no dev image recorded for the template, the build sandbox is refused
/// and the turn still answers — a refusal is said, never a failed run.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class PocChatTurnTests
{
    [Fact]
    public async Task PocTurn_NoPocYet_RunsPocBuildAndRepliesWithTheModelsText()
    {
        await using var harness = BuildHarness();
        harness.ChatClient.EnqueueText("What should the app be called?");

        await using var scope = harness.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISpecDialogTurnRunner>()
            .RunTurnAsync(State("build me a small booking app"), new TurnPoster("U1", false), CancellationToken.None);

        result.Reply.Should().Contain("What should the app be called?");
        result.Outcome.Should().BeOfType<AnswerOutcome>();
        harness.ChatClient.ScriptedInvocationCount.Should().Be(1, "the poc-builder master answered the turn once");
    }

    // 2026-12-14-666cc: a PoC turn draws sketches — write_mock and read_mock are on its surface, unmerged.
    [Fact]
    public async Task PocTurn_IsOfferedWriteMockAndReadMock()
    {
        await using var harness = BuildHarness();
        harness.ChatClient.EnqueueText("Here is the start page.");

        await using var scope = harness.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISpecDialogTurnRunner>()
            .RunTurnAsync(State("sketch the start page first"), new TurnPoster("U1", false), CancellationToken.None);

        harness.ChatClient.FirstOptions!.Tools!.Select(t => t.Name).Should().Contain(["write_mock", "read_mock"]);
    }

    private static RealCompositionHarness BuildHarness() =>
        RealCompositionHarness.Build(FixturePaths.For(FixturePaths.Default), services =>
        {
            services.RemoveAll<ISkillsCatalogResolver>();
            services.AddSingleton<ISkillsCatalogResolver>(new StubSkillsCatalogResolver());
            // The release records real dev images in dev-images.json; this turn pins the case where none is recorded.
            services.RemoveAll<PocTemplateDevImages>();
            services.AddSingleton(PocTemplateDevImages.Given("ghcr.io/example/poc-template-dev", new Dictionary<string, string>()));
            services.RemoveAll<IProjectMapStore>();
            services.AddSingleton<IProjectMapStore>(new CannedProjectMapStore(new ProjectMap(
                "csharp", ["net8"], [new Module("src", ModuleRole.Production, [])], [], [], new Conventions(null, null, null),
                new CiConfig(false, null, null, null))));
        });

    private static ConversationState State(string userTurn) => new()
    {
        JobId = "sess-poc-chat",
        ChannelId = "C-harness",
        UserId = "U-harness",
        Platform = "dashboard",
        Project = "fixture-spec-dialog",
        TicketId = string.Empty,
        StartedAt = DateTimeOffset.UtcNow,
        Mode = ConversationMode.SpecDialog,
        ThreadId = "th-poc-chat",
        Transcript = [new TranscriptTurn(TranscriptRole.User, userTurn, DateTimeOffset.UtcNow)],
        Scope = new ActiveScope { Project = "fixture-spec-dialog", Repos = ["spec-dialog-fixture"] },
        IsPocChat = true,
    };

    private sealed class StubSkillsCatalogResolver : ISkillsCatalogResolver
    {
        public Task<CatalogResolution> EnsureResolvedAsync(SkillsConfig config, CancellationToken cancellationToken) =>
            Task.FromResult(new CatalogResolution(
                "/tmp/agentsmith-harness/empty-catalog", "harness", SkillsSourceMode.Default, "https://stub.test/catalog", FromCache: true));
    }

    private sealed class CannedProjectMapStore(ProjectMap map) : IProjectMapStore
    {
        public Task<ProjectMap?> TryGetAsync(string cacheKeyId, string contentHash, CancellationToken cancellationToken) =>
            Task.FromResult<ProjectMap?>(null);

        public Task SetAsync(string cacheKeyId, string contentHash, ProjectMap value, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<ProjectMap>> ListByPrefixAsync(string cacheKeyPrefix, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ProjectMap>>([map]);
    }
}
