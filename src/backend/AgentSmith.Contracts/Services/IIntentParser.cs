using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// Parses the free text of a PR/MR comment command into a pipeline request. The
/// canonical implementation is LlmIntentParser — the post-slash body can be written in
/// any language or phrasing and the LLM resolves it against the configured projects and
/// the pipeline catalog. 2026-12-06-d153f: the CLI's free-text run is gone, so this is
/// the parser's only entry.
/// </summary>
public interface IIntentParser
{
    /// <summary>
    /// p0146e: resolves pipeline and project (plus optional ticket) from the comment body.
    /// </summary>
    Task<PipelineRequest> ParseToPipelineRequestAsync(
        string userInput, string configPath, CancellationToken cancellationToken);
}
