using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Tests.Architecture;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: pinned before the guarded chart was written, and kept — today's fill, the chart Install writes and the
/// render, each with no guard value. The chart's guard-off text (<see cref="PocChartGuard"/>: every
/// '{{- if .Values.guard.enabled }}' branch dropped, its else kept) must equal the chart as it was, below the marker line;
/// the fill and the render of the starter as it was must give the same bytes. Regenerate with
/// CODEABLY_WRITE_POC_CHARACTERISATION=1 only for a deliberate change, and read the diff.
/// </summary>
public sealed class PocRenderCharacterisationTests
{
    private const string WriteFlag = "CODEABLY_WRITE_POC_CHARACTERISATION";

    [Theory]
    [InlineData("templates/deployment.yaml", "chart-deployment.golden")]
    [InlineData("templates/service.yaml", "chart-service.golden")]
    [InlineData("templates/httproute.yaml", "chart-httproute.golden")]
    public void Chart_WithTheGuardOff_IsTodaysChart(string path, string golden)
    {
        var chart = new PocAppTemplateDefaults(new PocYamlFill()).RenderChart(PocRenderRig.Target());
        var text = chart.Single(f => f.Name == path).Text;

        Pin(golden, PocChartGuard.Off(text), skipMarker: true);
    }

    [Fact]
    public void Fill_OfTodaysStarter_IsUnchanged()
    {
        var starter = Read("starter-poc.golden");

        Pin("starter-fill.golden", PocPlaceholders.Fill(starter, PocRenderRig.Input()), skipMarker: false);
    }

    [Fact]
    public void Render_OfTodaysStarter_IsUnchanged()
    {
        var template = new PocTemplate([new PocTemplateFile("poc.yaml", Read("starter-poc.golden"))], []);

        Pin("starter-render.golden", Compose(template), skipMarker: false);
    }

    [Fact]
    public void Render_OfTheLegacyTemplate_IsUnchanged() =>
        Pin("legacy-render.golden", Compose(PocRenderRig.DefaultTemplate()), skipMarker: false);

    private static string Compose(PocTemplate template)
    {
        var input = PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true));
        var (rendered, refused) = PocRenderRig.Render().Render(template, input);
        rendered.Should().NotBeNull(refused);
        return new PocDeployFile().Compose(input.Name, rendered!.Documents, new PocDeployFile().Documents(PocRenderRig.SealedText));
    }

    private static void Pin(string golden, string actual, bool skipMarker)
    {
        if (Environment.GetEnvironmentVariable(WriteFlag) == "1")
        {
            File.WriteAllText(PathOf(golden), actual);
            return;
        }
        Body(actual, skipMarker).Should().Be(Body(Read(golden), skipMarker), $"{golden} pins today's output; regenerate it deliberately");
    }

    private static string Body(string text, bool skipMarker) => skipMarker ? text[(text.IndexOf('\n') + 1)..] : text;

    // The starter as it was is itself pinned: written once, from the starter of the day, when it is missing.
    private static string Read(string golden)
    {
        if (golden == Starter && !File.Exists(PathOf(golden)) && Environment.GetEnvironmentVariable(WriteFlag) == "1")
            File.WriteAllText(PathOf(golden), PocRenderRig.StarterTemplate().Files[0].Text);
        return Text(golden);
    }

    private const string Starter = "starter-poc.golden";

    private static string Text(string golden) => File.ReadAllText(PathOf(golden)).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string PathOf(string golden) =>
        Path.Combine(ArchitectureSources.TestSourceRoot, "Pocs", "GitOps", "Characterisation", golden);
}
