using System.Net;
using System.Text;
using AgentSmith.Contracts.Constants;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Services.Factories.ChatClientBuilders;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.AI;

namespace AgentSmith.Tests.Factories;

/// <summary>
/// 2026-12-14-666ck: observed through the builders' test transport, a model on another provider or endpoint is sent
/// its own key and never the agent's.
/// </summary>
public sealed class ModelKeyOnTheWireTests
{
    private static readonly Contracts.Services.ICredentialResolver Credentials = TestCredentials.Isolated(new()
    {
        ["AGENT_KEY"] = "sk-agent-openai", ["CLAUDE_ENTRY_KEY"] = "sk-ant-api03-entry",
        ["COMPAT_KEY"] = "compat-entry", [AgentEnvKeys.OpenAiApiKey] = "sk-env-openai",
    });

    private static AgentConfig OpenAiAgent() => new() { Type = "openai", ApiKeySecret = "AGENT_KEY" };

    [Fact]
    public async Task ClaudeBuilder_ClaudeEntryOnAnOpenAiAgent_SendsTheEntrysKey()
    {
        var handler = new Recording(AnthropicResponse);
        var entry = new ModelAssignment { Model = "claude-sonnet-5", ProviderType = "anthropic", ApiKeySecret = "CLAUDE_ENTRY_KEY" };

        await new ClaudeChatClientBuilder(Credentials, handler).Build(OpenAiAgent(), entry)
            .GetResponseAsync([new ChatMessage(ChatRole.User, "hi")]);

        handler.Headers.Should().Contain("sk-ant-api03-entry").And.NotContain("sk-agent-openai");
    }

    [Fact]
    public void ClaudeBuilder_ClaudeEntryWithoutAKeyOnAnOpenAiAgent_DoesNotBorrowTheAgents()
    {
        var entry = new ModelAssignment { Model = "claude-sonnet-5", ProviderType = "anthropic" };

        var build = () => new ClaudeChatClientBuilder(TestCredentials.Isolated(new() { ["AGENT_KEY"] = "sk-agent-openai" }))
            .Build(OpenAiAgent(), entry);

        build.Should().Throw<InvalidOperationException>().WithMessage($"*{AgentEnvKeys.AnthropicApiKey}*");
    }

    [Fact]
    public async Task OpenAiBuilder_EntryAtAnotherEndpoint_SendsItsOwnKeyNeverTheAgents()
    {
        var own = new Recording(OpenAiResponse);
        await Send(own, new ModelAssignment { Model = "m", Endpoint = "https://third-party.example/v1", ApiKeySecret = "COMPAT_KEY" });
        var none = new Recording(OpenAiResponse);
        await Send(none, new ModelAssignment { Model = "m", Endpoint = "https://third-party.example/v1" });

        own.Headers.Should().Contain("Bearer compat-entry");
        none.Headers.Should().Contain($"Bearer {OpenAiChatClientBuilder.UnauthenticatedKey}").And.NotContain("sk-agent-openai");
    }

    [Fact]
    public void OpenAiBuilder_EntrysNamedKeyWithNoValue_IsRefusedByTheEntrysName()
    {
        var entry = new ModelAssignment { Model = "m", Endpoint = "https://third-party.example/v1", ApiKeySecret = "MISSING_KEY" };

        var build = () => new OpenAiChatClientBuilder(Credentials, new Recording(OpenAiResponse)).Build(OpenAiAgent(), entry);

        build.Should().Throw<InvalidOperationException>().WithMessage("*'MISSING_KEY'*");
    }

    private static Task Send(Recording handler, ModelAssignment entry) =>
        new OpenAiChatClientBuilder(Credentials, handler).Build(OpenAiAgent(), entry)
            .GetResponseAsync([new ChatMessage(ChatRole.User, "hi")]);

    private const string AnthropicResponse = """
        {"id":"msg_test","type":"message","role":"assistant","model":"claude-sonnet-5",
         "content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn","usage":{"input_tokens":1,"output_tokens":1}}
        """;

    private const string OpenAiResponse = """
        {"id":"c","object":"chat.completion","created":1,"model":"m",
         "choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],
         "usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}
        """;

    private sealed class Recording(string response) : HttpMessageHandler
    {
        public string Headers { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Headers = string.Join("\n", request.Headers.Select(h => $"{h.Key}: {string.Join(",", h.Value)}"));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json"),
            });
        }
    }
}
