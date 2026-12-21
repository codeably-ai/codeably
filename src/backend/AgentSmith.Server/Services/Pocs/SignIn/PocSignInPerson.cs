using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the person a sign-in names — sub as the principal, the installation's name claim as the display name,
/// and the email from the claim pocs.audience.email_claim names (empty: the name claim). Read off the token alone.
/// </summary>
internal sealed class PocSignInPerson(TokenAuthorityConfig auth, TicketProjects projects)
{
    public PocSignInViewer Of(long pocId, ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var principal = SpecDialogOwnership.PrincipalOf(user);
        var name = user.FindFirst(auth.NameClaim)?.Value ?? user.Identity?.Name ?? principal;
        var emailClaim = projects.Config().Pocs.Audience.EmailClaim;
        var email = user.FindFirst(string.IsNullOrWhiteSpace(emailClaim) ? auth.NameClaim : emailClaim.Trim())?.Value;
        return new PocSignInViewer(pocId, principal, name, string.IsNullOrWhiteSpace(email) ? null : email.Trim());
    }
}
