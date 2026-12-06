using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Admin.Secrets;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: each catalog secret as <see cref="SecretValuesReader"/> states it — set when its environment variable
/// holds a value or a value is stored, with when it was stored. Never a value.
/// </summary>
public sealed class SecretOverviewReader(SecretValuesReader values) : ISecretOverviewReader
{
    public async Task<IReadOnlyList<SecretOverviewView>> ReadAsync(CancellationToken cancellationToken)
    {
        var view = await values.ReadAsync(cancellationToken);
        return [.. view.Secrets.Select(s => new SecretOverviewView(s.Name, s.FromEnvironment || s.Stored is not null, s.Stored?.SetAt))];
    }
}
