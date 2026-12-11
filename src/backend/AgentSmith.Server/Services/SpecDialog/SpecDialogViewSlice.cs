using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-12-11-470dc: the view a reader that polls asks for — with a step cursor, only the running turn's steps after it,
/// and the project list and the transcript only when <c>include</c> names them ("projects", "transcript", comma-separated).
/// Without a cursor the view is whole, as every caller before the cursor read it.
/// </summary>
public sealed class SpecDialogViewSlice
{
    public const string Projects = "projects";
    public const string Transcript = "transcript";

    public SpecDialogView Slice(SpecDialogView view, int? sinceSeq, string? include)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (sinceSeq is not { } since) return view;
        var asked = (include ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return view with
        {
            Projects = asked.Contains(Projects) ? view.Projects : [],
            Session = view.Session is null || asked.Contains(Transcript) ? view.Session : view.Session with { Transcript = [] },
            Turn = view.Turn with { Steps = [.. view.Turn.Steps.Where(step => step.Seq > since)] },
        };
    }
}
