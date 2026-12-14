using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;

namespace AgentSmith.Application.Services.SpecDialog;

/// <summary>
/// 2026-12-14-666cc: the PoC builder's "Sketch to build from" — the sketch the person accepted with Build it like this, by
/// key and version, read with read_mock. Called a sketch, never a template: the template is the installation's starter app.
/// </summary>
internal static class PocBuildSketchSection
{
    internal static string Render(PocBuildTurn? turn)
    {
        if (turn?.Sketch is not { } sketch) return string.Empty;
        return $"""

            ## Sketch to build from
            The person accepted sketch {sketch.Key} v{sketch.Version} with Build it like this. Read it with read_mock (name
            {sketch.Key}, version {sketch.Version}) and build that screen in {PocBuildPaths.Root} after it: its layout, fields and
            wording. The sketch is a picture of the screen, not code to copy.

            """;
    }
}
