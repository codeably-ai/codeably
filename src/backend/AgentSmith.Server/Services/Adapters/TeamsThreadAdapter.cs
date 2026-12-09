using System.Text.Json.Nodes;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Teams' thread poster. A Teams conversation id is already thread-scoped, so the channel is
/// the whole address — except for the service URL, which is known only from an inbound
/// activity. A binding carries the URL it was started under, and it is registered again before
/// posting, so a replica that never heard from the conversation still replies to its region.
/// 2026-12-07-dce3b: a private reply goes to the bot's one-to-one chat with the person, created through the Bot
/// Framework with the message's tenant (else TEAMS_TENANT_ID), and only once it arrived the thread gets a pointer.
/// 2026-12-08-c513a: a running turn is a typing activity, sent again every few seconds because Teams lets it fade.
/// </summary>
public sealed class TeamsThreadAdapter(
    TeamsApiClient api,
    TeamsServiceUrls serviceUrls,
    TeamsCardBuilder cards,
    TeamsAdapterOptions options,
    ILogger<TeamsThreadAdapter> logger) : IChatThreadAdapter
{
    public string Platform => DispatcherDefaults.PlatformTeams;

    public string? ReplyEndpointFor(string channelId) => serviceUrls.For(channelId);

    public Task PostAsync(ChatThread thread, string text, CancellationToken cancellationToken) =>
        SendAsync(thread, Message(text), cancellationToken);

    public async Task<PostedMessage> PostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken) =>
        new(await SendAsync(thread,
            TeamsApiClient.WrapCardInActivity(cards.BuildQuestionCard(question), $"Question: {question.Text}"),
            cancellationToken));

    public async Task ClearQuestionAsync(
        ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken)
    {
        if (thread.ReplyEndpoint is { Length: > 0 } endpoint) serviceUrls.Register(thread.ChannelId, endpoint);
        await api.UpdateActivityAsync(thread.ChannelId, messageId,
            TeamsApiClient.WrapCardInActivity(cards.BuildAnsweredCard(questionText, outcome)), cancellationToken);
    }

    public async Task<bool> PostPrivatelyAsync(
        ChatThread thread, ChatPrivateAddress to, string text, string pointer, CancellationToken cancellationToken)
    {
        try
        {
            if (thread.ReplyEndpoint is { Length: > 0 } endpoint) serviceUrls.Register(thread.ChannelId, endpoint);
            var personal = await api.CreatePersonalConversationAsync(thread.ChannelId, "28:" + options.AppId,
                to.Account.ChatUserId, to.Tenant is { Length: > 0 } tenant ? tenant : options.TenantId, cancellationToken);
            if (personal is null || await api.SendActivityAsync(personal, Message(text), cancellationToken) is null) return false;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Private Teams reply to {User} failed", to.Account.ChatUserId);
            return false;
        }
        await PointAsync(thread, pointer, cancellationToken);
        return true;
    }

    private async Task PointAsync(ChatThread thread, string pointer, CancellationToken cancellationToken)
    {
        try
        {
            if (await SendAsync(thread, Message(pointer), cancellationToken) is not null) return;
            logger.LogWarning("Pointer to a private Teams reply in {Conversation} was not sent", thread.ChannelId);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Pointer to a private Teams reply in {Conversation} failed", thread.ChannelId);
        }
    }

    public TimeSpan? BusyRepeat => TypingRepeat;

    private static readonly TimeSpan TypingRepeat = TimeSpan.FromSeconds(3); // not a limit: Teams shows a typing activity about this long

    public async Task ShowBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken) =>
        await SendAsync(thread, new JsonObject { ["type"] = "typing" }, cancellationToken);

    private static JsonObject Message(string text) => new() { ["type"] = "message", ["text"] = text };

    private Task<string?> SendAsync(ChatThread thread, JsonObject activity, CancellationToken cancellationToken)
    {
        if (thread.ReplyEndpoint is { Length: > 0 } endpoint) serviceUrls.Register(thread.ChannelId, endpoint);
        return api.SendActivityAsync(thread.ChannelId, activity, cancellationToken);
    }
}
