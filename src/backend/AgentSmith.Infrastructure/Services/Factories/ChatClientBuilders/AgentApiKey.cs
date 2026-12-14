using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Services.Factories.ChatClientBuilders;

/// <summary>
/// 2026-11-18-9ae8: a model's provider key — the secret <see cref="ModelAssignment.EffectiveKeySecret"/> names first,
/// then the provider's variables in order, each resolved by <see cref="ICredentialResolver.Named"/>: the environment
/// variable when it holds a value, else the catalog secret of that name, whose value may be the one stored in the admin
/// area. 2026-12-14-666ck: the agent's own secret reaches a model only on the agent's provider at the agent's endpoint.
/// </summary>
public sealed class AgentApiKey(ICredentialResolver credentials)
{
    public string? Resolve(AgentConfig agent, ModelAssignment assignment, params string[] fallbacks) =>
        Own(agent, assignment) ?? fallbacks.Select(credentials.Named).FirstOrDefault(value => value is not null);

    /// <summary>The value of the secret the model's key is read from; null when none is named or it has no value.</summary>
    public string? Own(AgentConfig agent, ModelAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(assignment);
        var name = assignment.EffectiveKeySecret(agent);
        return string.IsNullOrEmpty(name) ? null : credentials.Named(name);
    }
}
