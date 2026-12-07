using AgentSmith.Application.Prompts;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.PipelineHarness.Evals;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.SpecDialog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-06-9801a: the two dashboard design turns the golden pins render — an unbound first turn on an upload, and a
/// turn bound to a ticket — through the real composition and the embedded catalog, with every value that would vary
/// between runs fixed: the clock, the conversation's job id, the transcript's timestamps.
/// </summary>
internal static class DesignTurnGoldenFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private const string Project = "fixture-spec-dialog";
    private const string Repo = "spec-dialog-fixture";

    public static RealCompositionHarness Build() =>
        RealCompositionHarness.Build(FixturePaths.For(FixturePaths.Default), services =>
        {
            services.RemoveAll<ISkillsCatalogPath>();
            services.AddSingleton<ISkillsCatalogPath, EmbeddedSkillsCatalogPath>();
            services.RemoveAll<IPromptCatalog>();
            services.AddPromptCatalog();
            services.RemoveAll<ISandboxHeartbeatProbe>();
            services.AddSingleton<ISandboxHeartbeatProbe>(new AliveSandboxHeartbeat());
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FrozenClock(Now));
        });

    /// <summary>An unbound conversation with an upload and no subject yet, so the turn may name it.</summary>
    public static async Task<ConversationState> UnboundAsync(RealCompositionHarness harness)
    {
        var state = await OpenAsync(harness, "d-golden-unbound", "golden-unbound", null);
        await using var scope = harness.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReferenceSetRepository>().AddAsync(state.JobId,
            [new ReferenceFile { RelativePath = "app/a.cs", MediaType = "application/octet-stream", Content = "class A { }"u8.ToArray() }],
            default);
        return Said(state, "rebuild the uploaded app");
    }

    /// <summary>A conversation bound to ticket 42, its text read once from the stub tracker as a binding reads it.</summary>
    public static async Task<ConversationState> BoundAsync(RealCompositionHarness harness)
    {
        var state = await OpenAsync(harness, "d-golden-bound", "golden-bound",
            TicketBinding.For("github-fixture", "github", "42", "Stub ticket"));
        await using var scope = harness.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TicketTextForConversation>().ReadAsync(
            state.JobId, scope.ServiceProvider.GetRequiredService<SpecDialogTurnScope>().Project(Project), "42", null, default);
        return Said(state, "what does this ticket need?");
    }

    public static async Task TurnAsync(
        RealCompositionHarness harness, ConversationState state, TurnSurface surface = TurnSurface.Person)
    {
        await using var scope = harness.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISpecDialogTurnRunner>()
            .RunTurnAsync(state, new TurnPoster("U1", false, Surface: surface), CancellationToken.None);
    }

    // The session id is a random mint; the pins need it fixed, so the opened row is given the fixture's own.
    private static async Task<ConversationState> OpenAsync(
        RealCompositionHarness harness, string dialog, string jobId, TicketBinding? ticket)
    {
        await using var scope = harness.Services.CreateAsyncScope();
        var opened = await scope.ServiceProvider.GetRequiredService<SpecDialogSessionManager>()
            .OpenAsync(DispatcherDefaults.PlatformDashboard, dialog, dialog, "U-golden",
                new ActiveScope { Project = Project, Repos = [Repo] }, CancellationToken.None, ticket);
        var db = scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
        var row = await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == opened.JobId);
        row.SessionId = jobId;
        await db.SaveChangesAsync();
        return opened with { JobId = jobId };
    }

    private static ConversationState Said(ConversationState state, string text) =>
        state.AppendTurn(new TranscriptTurn(TranscriptRole.User, text, Now));

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
