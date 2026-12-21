using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: the name an audience change is recorded under — the caller's display name, else their sub.</summary>
internal static class PocAudienceActor
{
    public static string Of(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return DisplayName.Of(user) ?? user.Identity?.Name ?? SpecDialogOwnership.PrincipalOf(user);
    }
}
