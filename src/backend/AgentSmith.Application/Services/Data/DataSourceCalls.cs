using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-21-09b1a: how one connector read runs, by the connection's kind — under the timeout, and with the token it reads
/// with: a delegated connection the person's (<see cref="IDelegatedTokens"/>, 2026-12-20-7534d), a technical mail connection
/// its app-only token (<see cref="IMailAppTokens"/>), any other none. No token, the refusal saying why.
/// </summary>
public sealed class DataSourceCalls(IDelegatedTokens delegated, IMailAppTokens app)
{
    public async Task<(DataSourceCall? Call, string? Refusal)> ForAsync(McpServerEntity entity, DataCaller caller, int timeoutSeconds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(caller);
        DelegatedToken? token = entity.Mode == ConnectionModes.Delegated ? await delegated.AccessForAsync(caller.Principal ?? string.Empty, entity, ct)
            : entity.Type == ConnectionTypes.Mail ? await app.AccessForAsync(entity, ct)
            : null;
        if (token is null) return (new DataSourceCall(timeoutSeconds), null);
        return token.Token is { } held ? (new DataSourceCall(timeoutSeconds, held), null) : (null, token.Refusal);
    }
}
