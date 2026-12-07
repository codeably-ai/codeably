using AgentSmith.Application.Services.SpecDialog.Surface;
using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Application.Prompts;

/// <summary>
/// 2026-12-06-9801b: the design-partner master's surface tokens and their values for a turn's surface. A person's
/// values are the paragraphs the skill carried before they became tokens, byte for byte; an agent's tell the master its
/// counterpart is an agent acting for the operator, that nothing renders beside its reply, and that the counterpart
/// decides an offered draft. Masters without the tokens never render them.
/// </summary>
public static class SurfacePromptTokens
{
    public const string Role = "SurfaceRole";
    public const string FilingOffer = "SurfaceFilingOffer";
    public const string Questions = "SurfaceQuestions";
    public const string Reply = "SurfaceReply";

    public static IReadOnlyDictionary<string, string> For(TurnSurface surface) => surface == TurnSurface.Agent
        ? Values(AgentSurfacePrompt.Role, AgentSurfacePrompt.FilingOffer, AgentSurfacePrompt.Questions, AgentSurfacePrompt.Reply)
        : Values(PersonSurfacePrompt.Role, PersonSurfacePrompt.FilingOffer, PersonSurfacePrompt.Questions, PersonSurfacePrompt.Reply);

    private static Dictionary<string, string> Values(string role, string filingOffer, string questions, string reply) =>
        new(StringComparer.Ordinal) { [Role] = role, [FilingOffer] = filingOffer, [Questions] = questions, [Reply] = reply };
}
