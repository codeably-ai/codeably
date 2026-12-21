using System.Security.Claims;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Delegated;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: a person connects a delegated connection and revokes their grant. Connect exchanges the token the
/// person signed in with — the authority's own, never a personal token or a chat assertion, which no authority exchanges —
/// on their behalf (Entra on-behalf-of) and keeps the refresh token in the vault; Revoke deletes the grant, its consents and
/// its token. Another person's grant does not exist for the caller.
/// </summary>
internal sealed class DelegatedGrantWriter(
    DelegatedGrantStore grants, DelegatedEntraClients clients, EntraDelegatedTokens entra, DelegatedTokens tokens,
    IConfigStore store, TimeProvider clock, ILogger<DelegatedGrantWriter> logger)
{
    public const string SignInWithBrowser =
        "A personal access token cannot connect a delegated connection: the authority exchanges only the token you signed in with. Sign in with the browser.";

    public async Task<PocRefusal?> ConnectAsync(ClaimsPrincipal user, PresentedCredential? credential, string connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (credential is null || user.Identity?.IsAuthenticated != true) return new PocRefusal(StatusCodes.Status401Unauthorized, "Sign in first.");
        if (credential.IsIssuedHere || user.PersonalTokenId() is not null) return new PocRefusal(StatusCodes.Status403Forbidden, SignInWithBrowser);
        if (Delegated(store, connection) is not { } entity) return PocRefusal.NotFound;
        var (client, invalid) = clients.For(entity);
        if (client is null) return PocRefusal.Conflict(invalid!);
        try
        {
            return await KeepAsync(SpecDialogOwnership.PrincipalOf(user), entity, await entra.OnBehalfOfAsync(client, new SecretInput(credential.Token), ct), ct);
        }
        catch (EntraGrantException ex)
        {
            logger.LogWarning(ex, "Connecting delegated connection {Connection} on a person's behalf failed", entity.Id);
            return new PocRefusal(ex.Error == "unreachable" ? StatusCodes.Status502BadGateway : StatusCodes.Status409Conflict,
                $"Entra did not connect '{entity.Id}' on your behalf: {ex.Message}");
        }
    }

    /// <summary>Deletes the caller's grant, its consents and its refresh token; false when the caller holds no such grant.</summary>
    public async Task<bool> RevokeAsync(ClaimsPrincipal user, long grantId, CancellationToken ct)
    {
        var grant = await grants.FindAsync(grantId, ct);
        if (grant is null || grant.Principal != SpecDialogOwnership.PrincipalOf(user)) return false;
        await grants.DeleteAsync(grant, ct);
        tokens.Forget(grant.Id);
        return true;
    }

    /// <summary>The delegated connection of the catalog under this name; null for any other.</summary>
    public static McpServerEntity? Delegated(IConfigStore store, string connection) =>
        store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, connection?.Trim()) && c.Mode == ConnectionModes.Delegated);

    private async Task<PocRefusal?> KeepAsync(string principal, McpServerEntity entity, EntraDelegatedAnswer answer, CancellationToken ct)
    {
        if (answer.RefreshToken is not { } refresh)
            return PocRefusal.Conflict($"Entra granted '{entity.Id}' no refresh token: its client must be allowed offline_access.");
        var (id, problem) = await grants.LiveAsync(principal, entity.Id, answer.Scopes, clock.GetUtcNow().UtcTicks, refresh, ct);
        if (id is null) return new PocRefusal(StatusCodes.Status503ServiceUnavailable, problem!);
        tokens.Keep(id.Value, answer);
        return null;
    }
}
