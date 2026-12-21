using System.Globalization;
using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Services.DeployWatch;

/// <summary>2026-12-20-7534i: the deploy-watch master's question — the windows, the versions and the shipped specs' files —
/// and the closing that asks for the signatures, seeded on the pipeline for the finding master's prompt.</summary>
public static class DeployWatchPrompt
{
    public const string Closing =
        "## Your answer\n\nRead the errors of both windows with the project's connections (connection_call), group them into "
        + "signatures, and answer with ONE JSON object and nothing else:\n"
        + "{\"signatures\": [{\"signature\": \"exception and where\", \"new\": true, \"spec\": \"spec id or null\", "
        + "\"confidence\": \"high|medium|low\", \"evidence\": [{\"connection\": \"name\", \"query\": \"what you sent\", "
        + "\"showed\": \"what it showed\"}], \"files\": [\"repo/path\"]}], \"note\": \"what limited the attribution\"}\n"
        + "A signature absent before T0 is new. A frame in a file only that spec changed is high, in a file several changed is "
        + "medium, none is low. Under GitOps settle is the merge, not the rollout: say so in the note when the after window may "
        + "start before the rollout.";

    public static string Question(PipelineContext pipeline, DeployWatchChangeSet changes)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(changes);
        var at = DateTimeOffset.Parse(pipeline.Text(ContextKeys.DeployWatchAt) ?? throw new InvalidOperationException(
            "A deploy-watch run needs DeployWatchAt."), CultureInfo.InvariantCulture);
        var window = TimeSpan.FromMinutes(int.Parse(pipeline.Text(ContextKeys.DeployWatchWindowMinutes) ?? "0", CultureInfo.InvariantCulture));
        string Iso(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        return $"Deploy of version {pipeline.Text(ContextKeys.DeployWatchVersion)} to environment "
            + $"'{pipeline.Text(ContextKeys.DeployWatchEnvironment)}' (previous green version: "
            + $"{pipeline.Text(ContextKeys.DeployWatchPreviousVersion) ?? "none"}). T0 is {Iso(at)}.\n"
            + $"Before: [{Iso(at - window)}, {Iso(at)}). After: [{Iso(at)}, {Iso(at + window)}).\n\n"
            + $"## Specs this deploy shipped and the files they changed\n\n{changes.Render()}";
    }
}
