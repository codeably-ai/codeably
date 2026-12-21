using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the user prompt of a master whose output_schema is finding — the seeded question, under the
/// closing that asks for one finding.</summary>
public static class InvestigationPrompt
{
    public const string Closing =
        "## Your answer\n\nFind the cause with the project's connections (connection_call) and the code. Then answer with ONE "
        + "JSON object and nothing else:\n"
        + "{\"cause\": \"what goes wrong and why\", \"confidence\": \"high|medium|low\", "
        + "\"evidence\": [{\"connection\": \"name\", \"query\": \"what you sent\", \"showed\": \"what it showed\"}], "
        + "\"files\": [\"repo/path\"]}\n"
        + "Quote the evidence as the connection answered it. A cause you could not show is said with confidence low.";

    public static string Build(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var question = pipeline.Text(ContextKeys.InvestigationQuestion)?.Trim() ?? "No question was given; look for what fails.";
        return $"## The question\n\n{question}\n\n{pipeline.Text(ContextKeys.FindingClosing) ?? Closing}"; // 7534i: a run may set its own
    }
}
