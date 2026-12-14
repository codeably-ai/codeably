using AgentSmith.Application.Services;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Factories;
using AgentSmith.Infrastructure.Services.Factories.ChatClientBuilders;
using AgentSmith.Infrastructure.Services.Providers.Agent;
using AgentSmith.Infrastructure.Services.RateLimiting;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Factories;

/// <summary>
/// 2026-12-14-666ck: the rate budget of an Anthropic catalog entry on another provider's agent is sized from the
/// entry's own key — the key the Claude builder sends it — never from the agent's.
/// </summary>
public sealed class ChatClientFactoryRateKeyTests
{
    [Fact]
    public void Create_AnthropicEntryOnAnOpenAiAgent_SizesItsBudgetFromTheEntrysKey()
    {
        var registry = new RecordingRegistry();
        var agent = new AgentConfig
        {
            Type = "openai", ApiKeySecret = "AGENT_KEY",
            Catalog = new() { ["sonnet"] = new CatalogModel { Model = "claude-sonnet-5", ProviderType = "anthropic", ApiKeySecret = "ENTRY_KEY" } },
            Models = new ModelRegistryConfig { Primary = new ModelAssignment { Use = "sonnet" } },
        };

        Factory(registry, TestCredentials.Isolated(new() { ["AGENT_KEY"] = "sk-ant-api03-agent", ["ENTRY_KEY"] = "sk-ant-oat01-entry" }))
            .Create(agent, TaskType.Summarization);

        registry.Options.Should().ContainSingle().Which.RequestsPerMinute.Should().Be(5, "the entry's subscription key picks the tight tier");
    }

    private static ChatClientFactory Factory(ILlmRateLimiterRegistry registry, ICredentialResolver credentials) => new(
        [new Builder()], EventTestStubs.NoOp, EventTestStubs.RunContext, new ModelPricingResolver(), registry,
        new ThrottleWaitReporter(), new NullRunTraceWriter(), TurnActivityRecorder.Silent(), new CompactionSummaryRequest(),
        new WindowDerivedCompaction(), new AgentSmith.Infrastructure.Services.ToolImages.ToolImageRelay(new(), new()),
        SecretValueMaskingChatClientTests.Masker(), NullLoggerFactory.Instance, credentials);

    private sealed class RecordingRegistry : ILlmRateLimiterRegistry
    {
        private readonly LlmRateLimiterRegistry _inner = new(NullLogger<LlmRateLimiterRegistry>.Instance);
        public List<LlmRateLimitOptions> Options { get; } = [];

        public ILlmRateLimiter GetOrCreate(ModelQuotaScope scope, LlmRateLimitOptions options)
        {
            Options.Add(options);
            return _inner.GetOrCreate(scope, options);
        }
    }

    private sealed class Builder : IChatClientBuilder
    {
        public IReadOnlyList<string> SupportedTypes { get; } = ["openai", "anthropic"];
        public bool AcceptsImageAfterToolResult => true;
        public IChatClient Build(AgentConfig agent, ModelAssignment assignment) =>
            new SecretValueMaskingChatClientTests.CapturingChatClient();
    }
}
