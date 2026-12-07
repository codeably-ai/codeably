using System.Security.Claims;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatThreads;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: whether a message gets a front-desk turn at all — the dashboard API serves the MCP tools the desk
/// reads with, the writer is a linked person (an unlinked one is offered the link), and dialogue.admin_agent names an
/// agent to run on. Each refusal is one line in the thread and starts no run.
/// </summary>
internal sealed class FrontDeskAdmission(
    IChatToolCalls calls, ChatThreadPerson persons, ChatThreadAdapters threads, ChatThreadReplies chat,
    FrontDeskReplies replies, IConfigurationLoader loader, ServerContext server)
{
    /// <summary>The person the turn runs as, or null once the thread was told why there is none.</summary>
    public async Task<ClaimsPrincipal?> AdmitAsync(ChatThread thread, ChatThreadMessage message, CancellationToken ct)
    {
        if (!calls.IsAvailable)
        {
            await threads.PostAsync(thread, chat.ApiOff(), ct);
            return null;
        }
        if (await persons.ResolveAsync(thread, message.Account, message.IsDirectMessage, ct) is not { } person) return null;
        if (HasAgent()) return person;
        await threads.PostAsync(thread, replies.NoAgent(), ct);
        return null;
    }

    /// <summary>dialogue.front_desk_history_chars, never negative.</summary>
    public int HistoryChars => Math.Max(0, Config().Dialogue.FrontDeskHistoryChars);

    private bool HasAgent()
    {
        try
        {
            InstallationProject.AdminAgent(Config());
            return true;
        }
        catch (ConfigurationException)
        {
            return false;
        }
    }

    private AgentSmithConfig Config() => loader.LoadConfig(server.ConfigPath);
}
