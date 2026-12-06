using AgentSmith.Contracts.Services;
using AgentSmith.PipelineHarness.Composition;
using AgentSmith.Server.Models;
using AgentSmith.Tests.Architecture;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-06-9801a: the dashboard's design turn, pinned byte for byte. The first model call of an unbound first turn
/// on an upload and of a ticket-bound turn — system prompt, user prompt, every tool's name, description and parameter
/// schema — rendered through the real composition and the embedded catalog, equals its committed golden file. A change
/// to what the dashboard's turn sees fails here until the files are regenerated with CODEABLY_WRITE_DESIGN_TURN_PINS=1,
/// so it is a reviewed diff.
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class DesignTurnGoldenPinTests
{
    public const string WriteFlag = "CODEABLY_WRITE_DESIGN_TURN_PINS";

    private static string GoldenDirectory => Path.Combine(
        ArchitectureSources.RepositoryRoot, "tests", "AgentSmith.PipelineHarness", "Presets", "Golden");

    [Fact]
    public Task UnboundFirstTurn_OnAnUpload_EqualsItsGoldenFile() =>
        PinAsync("design-turn-unbound.golden.txt", DesignTurnGoldenFixture.UnboundAsync);

    [Fact]
    public Task TicketBoundTurn_EqualsItsGoldenFile() =>
        PinAsync("design-turn-ticket-bound.golden.txt", DesignTurnGoldenFixture.BoundAsync);

    private static async Task PinAsync(string file, Func<RealCompositionHarness, Task<ConversationState>> open)
    {
        await using var harness = DesignTurnGoldenFixture.Build();
        var state = await open(harness);
        harness.ChatClient.EnqueueText("Noted.");

        await DesignTurnGoldenFixture.TurnAsync(harness, state);

        var rendered = DesignTurnRendering.Of(harness.ChatClient.CallMessages[0], harness.ChatClient.FirstOptions);
        MachinePaths(harness).Should().NotContain(p => rendered.Contains(p, StringComparison.Ordinal),
            "a pin that carries a machine path holds on one machine only");
        var path = Path.Combine(GoldenDirectory, file);
        if (Environment.GetEnvironmentVariable(WriteFlag) == "1")
        {
            Directory.CreateDirectory(GoldenDirectory);
            await File.WriteAllTextAsync(path, rendered);
            return;
        }

        rendered.Should().Be(await File.ReadAllTextAsync(path),
            $"what the dashboard's design turn sees changed; regenerate {file} with {WriteFlag}=1 and read the diff");
    }

    private static IEnumerable<string> MachinePaths(RealCompositionHarness harness) =>
        new[]
        {
            AppContext.BaseDirectory, Path.GetTempPath(), ArchitectureSources.RepositoryRoot,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            harness.Services.GetRequiredService<ISkillsCatalogPath>().Root,
        }.Select(p => p.TrimEnd(Path.DirectorySeparatorChar)).Where(p => p.Length > 1);
}
