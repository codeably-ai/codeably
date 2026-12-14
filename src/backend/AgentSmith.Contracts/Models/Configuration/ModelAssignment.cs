namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// Maps a task type to a specific model and token budget.
/// ProviderType and Endpoint are optional: null ProviderType answers on the agent's own
/// provider, and null Endpoint takes the agent's endpoint when the role runs on that provider
/// (<see cref="EffectiveEndpoint"/>).
/// </summary>
public sealed class ModelAssignment
{
    /// <summary>
    /// The name of an entry in the agent's <c>catalog:</c> this role answers with. When set it
    /// wins: every inline field beside it is ignored by <see cref="ModelRoleChain"/>.
    /// </summary>
    public string? Use { get; set; }

    public string Model { get; set; } = string.Empty;
    public int MaxTokens { get; set; } = 8192;
    public string? Deployment { get; set; }
    public string? ProviderType { get; set; }
    public string? Endpoint { get; set; }

    /// <summary>
    /// 2026-08-27-3eb1: the INPUT window the deployment behind this role accepts, in
    /// tokens. <see cref="MaxTokens"/> is the OUTPUT cap and says nothing about it, so a
    /// compaction threshold of 200000 could sit beside a deployment that refuses at
    /// 128000 and nothing could notice. Null (the default) means unstated: nothing is
    /// derived from it and the chain behaves as it did. It is a property of the
    /// DEPLOYMENT, not of the model name — a role reading gpt-4.1-mini against a
    /// 4o-mini deployment answers in the deployment's window.
    /// </summary>
    public int? ContextWindowTokens { get; set; }

    /// <summary>2026-11-25-9992k: the wire this role is called on — <see cref="ModelApi"/>; unset is Chat Completions,
    /// the path every OpenAI and Azure role took before.</summary>
    public string? Api { get; set; }

    /// <summary>2026-11-25-9992k: the reasoning effort the provider receives, as written (none, low, medium, high, xhigh,
    /// max — which ones a model takes is the provider's word). Only the Responses API carries it here.</summary>
    public string? ReasoningEffort { get; set; }

    /// <summary>2026-12-14-666ck: the name of the secret holding this role's key; see <see cref="EffectiveKeySecret"/>.</summary>
    public string? ApiKeySecret { get; set; }

    /// <summary>
    /// Where this role sends its requests: its own endpoint, else the agent's when the role
    /// runs on the agent's provider. <c>agent.endpoint</c> belongs to the agent's type (an
    /// Ollama host, an Azure resource, an OpenAI-compatible server), so a role that switches
    /// provider never inherits it.
    /// </summary>
    public string? EffectiveEndpoint(AgentConfig agent) =>
        !string.IsNullOrWhiteSpace(Endpoint) ? Endpoint
        : RunsOnAgentsProvider(agent) ? NullIfBlank(agent.Endpoint) : null;

    /// <summary>
    /// 2026-12-14-666ck: the secret this role's key is read from — its own, else the agent's only when the role runs on
    /// the agent's provider at the agent's endpoint, else none (the provider's own variables). The agent's key never goes
    /// to another provider or to another endpoint.
    /// </summary>
    public string? EffectiveKeySecret(AgentConfig agent)
    {
        if (!string.IsNullOrWhiteSpace(ApiKeySecret)) return ApiKeySecret;
        var atAgentsEndpoint = string.Equals(
            Comparable(EffectiveEndpoint(agent)), Comparable(agent.Endpoint), StringComparison.OrdinalIgnoreCase);
        return RunsOnAgentsProvider(agent) && atAgentsEndpoint ? NullIfBlank(agent.ApiKeySecret) : null;
    }

    /// <summary>Same provider as the agent's, an alias (claude/anthropic, gemini/google) counting as the same.</summary>
    private bool RunsOnAgentsProvider(AgentConfig agent) =>
        string.Equals(Canonical(NullIfBlank(ProviderType) ?? agent.Type), Canonical(agent.Type), StringComparison.OrdinalIgnoreCase);

    private static string Canonical(string type) =>
        type.Trim().ToLowerInvariant() switch { "anthropic" => "claude", "google" => "gemini", var other => other };

    private static string? Comparable(string? endpoint) => NullIfBlank(endpoint)?.Trim().TrimEnd('/');

    /// <summary>2026-11-20-24bd: the deployment this role's requests name — its own, else the agent's, else the model —
    /// as the OpenAI/Azure builder sends it and as the model place is keyed.</summary>
    public string EffectiveDeployment(AgentConfig agent) => Deployment ?? agent.Deployment ?? Model;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
