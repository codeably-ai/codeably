using System.Collections.Concurrent;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: <see cref="IDelegatedTokens"/> — a person's access token for a delegated connection from their live
/// grant. Kept for half its life, as <c>EntraPrincipalTokens</c> keeps its own; else refreshed with the stored refresh token,
/// the rotated one stored in its place. invalid_grant marks the grant expired. One refresh per grant at a time; the token
/// never reaches a log line, a record or an answer.
/// </summary>
internal sealed class DelegatedTokens(
    DelegatedGrantStore grants, DelegatedSecretValues secrets, DelegatedEntraClients clients, EntraDelegatedTokens entra,
    TimeProvider clock, ILogger<DelegatedTokens> logger) : IDelegatedTokens
{
    private readonly ConcurrentDictionary<long, (SecretInput Token, DateTimeOffset Until)> _kept = new();
    private readonly ConcurrentDictionary<long, SemaphoreSlim> _gates = new();

    public async Task<DelegatedToken> AccessForAsync(string principal, McpServerEntity connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var (client, invalid) = clients.For(connection);
        if (client is null) return DelegatedToken.Refused(invalid!);
        var grant = await grants.FindAsync(principal, connection.Id, ct);
        if (grant is null || grant.State != DelegatedGrantStates.Live)
            return DelegatedToken.Refused($"Connection '{connection.Id}' reads with your own access, and you hold no live grant over it: connect it on Your connections.");
        var gate = _gates.GetOrAdd(grant.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var token = Kept(grant.Id) ?? await RefreshAsync(grant, client, ct);
            if (token.Token is not null) await grants.TouchAsync(grant.Id, clock.GetUtcNow().UtcTicks, ct);
            return token;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Keeps an access token Entra just answered for half its life.</summary>
    public void Keep(long grantId, EntraDelegatedAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        // not a limit: renewed at half its life, so a token handed out stays good for at least that half; Entra's expiry decides
        _kept[grantId] = (answer.AccessToken, clock.GetUtcNow().AddSeconds(answer.ExpiresInSeconds / 2));
    }

    public void Forget(long grantId) => _kept.TryRemove(grantId, out _);

    private DelegatedToken? Kept(long grantId) =>
        _kept.TryGetValue(grantId, out var kept) && kept.Until > clock.GetUtcNow() ? new DelegatedToken(kept.Token, null) : null;

    private async Task<DelegatedToken> RefreshAsync(DelegatedGrant grant, EntraDelegatedClient client, CancellationToken ct)
    {
        if (await secrets.RefreshTokenAsync(grant.Id, ct) is not { } refresh)
            return DelegatedToken.Refused($"Your grant over connection '{grant.Connection}' has no readable refresh token: connect it again on Your connections.");
        try
        {
            var answer = await entra.RefreshAsync(client, refresh, ct);
            if (answer.RefreshToken is { } rotated) await grants.StoreRefreshAsync(grant.Id, rotated, grant.Principal, ct);
            Keep(grant.Id, answer);
            return new DelegatedToken(answer.AccessToken, null);
        }
        catch (EntraGrantException ex) when (ex.IsInvalidGrant)
        {
            logger.LogInformation(ex, "Entra refused the refresh token of delegated grant {GrantId} ({Connection}); the grant expired", grant.Id, grant.Connection);
            Forget(grant.Id);
            await grants.MarkExpiredAsync(grant.Id, ct);
            return DelegatedToken.Refused($"Your grant over connection '{grant.Connection}' expired (Entra refused its refresh token): connect it again on Your connections.");
        }
        catch (EntraGrantException ex)
        {
            logger.LogWarning(ex, "Refreshing delegated grant {GrantId} ({Connection}) failed", grant.Id, grant.Connection);
            return DelegatedToken.Refused($"Connection '{grant.Connection}' could not refresh your access: {ex.Message}");
        }
    }
}
