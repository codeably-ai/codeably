using AgentSmith.Contracts.Constants;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Services.Factories.ChatClientBuilders;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Factories;

/// <summary>
/// 2026-12-14-666ck: a model's key is its own secret; the agent's reaches it only on the agent's provider at the
/// agent's endpoint; otherwise the provider's own variables answer.
/// </summary>
public sealed class AgentApiKeyTests
{
    private static readonly AgentApiKey Keys = new(TestCredentials.Isolated(new()
    {
        ["AGENT_KEY"] = "agent-key", ["ENTRY_KEY"] = "entry-key", [AgentEnvKeys.AnthropicApiKey] = "provider-key",
    }));

    private static AgentConfig OpenAiAgent() =>
        new() { Type = "openai", Endpoint = "https://agent.example/v1", ApiKeySecret = "AGENT_KEY" };

    [Fact]
    public void Resolve_EntryNamesItsOwn_ThatKeyWins()
    {
        var entry = new ModelAssignment { Model = "m", ApiKeySecret = "ENTRY_KEY" };

        Keys.Resolve(OpenAiAgent(), entry, AgentEnvKeys.AnthropicApiKey).Should().Be("entry-key");
    }

    [Fact]
    public void Resolve_EntryOnTheAgentsProviderAndEndpoint_TakesTheAgentsKey()
    {
        Keys.Resolve(OpenAiAgent(), new ModelAssignment { Model = "m" }).Should().Be("agent-key");
        Keys.Resolve(OpenAiAgent(), new ModelAssignment { Model = "m", Endpoint = "https://agent.example/v1/" })
            .Should().Be("agent-key", "the agent's endpoint named again is still the agent's");
    }

    [Fact]
    public void Resolve_EntryOnAnotherProvider_NeverTakesTheAgentsKey()
    {
        var entry = new ModelAssignment { Model = "claude-sonnet-5", ProviderType = "anthropic" };

        Keys.Resolve(OpenAiAgent(), entry, AgentEnvKeys.AnthropicApiKey).Should().Be("provider-key");
        Keys.Own(OpenAiAgent(), entry).Should().BeNull();
    }

    [Fact]
    public void Resolve_EntryOnTheAgentsProviderAtAnotherEndpoint_NeverTakesTheAgentsKey()
    {
        var entry = new ModelAssignment { Model = "m", Endpoint = "https://third-party.example/v1" };

        Keys.Own(OpenAiAgent(), entry).Should().BeNull();
        entry.EffectiveKeySecret(OpenAiAgent()).Should().BeNull();
    }

    [Fact]
    public void EffectiveKeySecret_AgentWithoutEndpoint_EntryWithoutEndpoint_IsTheAgents()
    {
        var agent = new AgentConfig { Type = "claude", ApiKeySecret = "AGENT_KEY" };

        new ModelAssignment { Model = "m" }.EffectiveKeySecret(agent).Should().Be("AGENT_KEY");
        new ModelAssignment { Model = "m", ProviderType = "gemini" }.EffectiveKeySecret(agent).Should().BeNull();
    }

    [Fact]
    public void EffectiveKeySecret_ProviderAlias_CountsAsTheAgentsProvider()
    {
        var agent = new AgentConfig { Type = "claude", ApiKeySecret = "AGENT_KEY" };

        new ModelAssignment { Model = "m", ProviderType = "anthropic" }.EffectiveKeySecret(agent).Should().Be("AGENT_KEY");
        new ModelAssignment { Model = "m", ProviderType = "google" }.EffectiveKeySecret(new AgentConfig { Type = "gemini", ApiKeySecret = "G" })
            .Should().Be("G");
    }
}
