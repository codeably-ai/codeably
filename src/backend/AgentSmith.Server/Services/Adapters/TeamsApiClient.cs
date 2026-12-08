using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Handles Bot Framework REST API communication for sending
/// and updating activities in Teams conversations.
/// </summary>
public sealed class TeamsApiClient(
    HttpClient httpClient,
    BotFrameworkTokenProvider tokenProvider,
    TeamsServiceUrls serviceUrls,
    ILogger<TeamsApiClient> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private const string DefaultServiceUrl = "https://smba.trafficmanager.net/amer";

    internal void RegisterServiceUrl(string conversationId, string serviceUrl)
        => serviceUrls.Register(conversationId, serviceUrl);

    internal Task<string?> SendActivityAsync(
        string conversationId, JsonObject activity, CancellationToken cancellationToken) =>
        PostForIdAsync($"{GetServiceUrl(conversationId)}/v3/conversations/{conversationId}/activities", activity,
            conversationId, cancellationToken);

    /// <summary>2026-12-07-dce3b: creates (or reopens — the call is idempotent per bot and member) the bot's one-to-one
    /// chat with a member, at the service URL the conversation it was asked from is registered under, and registers the
    /// new conversation there. Its id, or null when the call failed.</summary>
    internal async Task<string?> CreatePersonalConversationAsync(
        string fromConversationId, string botId, string memberId, string tenantId, CancellationToken cancellationToken)
    {
        var serviceUrl = GetServiceUrl(fromConversationId);
        var id = await PostForIdAsync($"{serviceUrl}/v3/conversations", new JsonObject
        {
            ["bot"] = new JsonObject { ["id"] = botId },
            ["members"] = new JsonArray { new JsonObject { ["id"] = memberId } },
            ["channelData"] = new JsonObject { ["tenant"] = new JsonObject { ["id"] = tenantId } },
            ["isGroup"] = false,
        }, fromConversationId, cancellationToken);
        if (id is not null) serviceUrls.Register(id, serviceUrl);
        return id;
    }

    private async Task<string?> PostForIdAsync(
        string url, JsonObject payload, string conversationId, CancellationToken cancellationToken)
    {
        var token = await tokenProvider.GetTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(payload.ToJsonString(JsonOptions), Encoding.UTF8, "application/json");
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))?["id"]?.GetValue<string>();
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Teams API call failed for conversation {ConversationId}", conversationId);
            return null;
        }
    }

    internal async Task<bool> UpdateActivityAsync(
        string conversationId, string activityId, JsonObject activity,
        CancellationToken cancellationToken)
    {
        var url = $"{GetServiceUrl(conversationId)}/v3/conversations/{conversationId}/activities/{activityId}";
        var token = await tokenProvider.GetTokenAsync(cancellationToken);

        activity["id"] = activityId;
        using var request = new HttpRequestMessage(HttpMethod.Put, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(activity.ToJsonString(JsonOptions), Encoding.UTF8, "application/json");

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Teams update activity failed for {ActivityId}", activityId);
            return false;
        }
    }

    internal static JsonObject WrapCardInActivity(JsonObject card, string? fallbackText = null)
    {
        return new JsonObject
        {
            ["type"] = "message",
            ["text"] = fallbackText ?? "",
            ["attachments"] = new JsonArray
            {
                new JsonObject
                {
                    ["contentType"] = "application/vnd.microsoft.card.adaptive",
                    ["content"] = card,
                }
            },
        };
    }

    private string GetServiceUrl(string conversationId) =>
        serviceUrls.For(conversationId) ?? DefaultServiceUrl;
}
