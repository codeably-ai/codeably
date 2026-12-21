using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a name or email a sign-in carried, cut to the column — it is shown, not matched as a whole.</summary>
internal static class PocAudienceText
{
    public static string Fitted(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length <= PersistenceLimits.IndexedString ? text : text[..PersistenceLimits.IndexedString];
    }
}
