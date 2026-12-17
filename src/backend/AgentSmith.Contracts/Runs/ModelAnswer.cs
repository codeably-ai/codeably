using Microsoft.Extensions.AI;

namespace AgentSmith.Contracts.Runs;

/// <summary>
/// 2026-12-17-b7c1: what the model said in a response — the text of its assistant messages only. A tool loop's response
/// also carries the user message that shows a tool's images, captioned "[image from …]"; <see cref="ChatResponse.Text"/>
/// joins every message's text, so an answer read from it opened with those captions.
/// </summary>
public static class ModelAnswer
{
    public static string AnswerText(this ChatResponse response) =>
        new ChatResponse([.. response.Messages.Where(message => message.Role == ChatRole.Assistant)]).Text ?? string.Empty;
}
