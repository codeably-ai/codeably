using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// Opens a scoped spec-dialog session on a thread — the one act that creates a conversation.
/// <para>
/// 2026-09-22-2a86: the list, the resume and the fork left with the spellings that were their
/// only callers. What remains is reached by a typed "/spec" on the page and CONSTRUCTED by
/// <see cref="SpecDialogConversationResolver"/> for a page that already knows its project.
/// </para>
/// </summary>
public sealed class SpecDialogCommandHandler(
    SpecDialogSessionManager sessions,
    SpecDialogScopeResolver scopeResolver,
    SpecDialogReplyComposer composer,
    SpecDialogMessenger messenger)
{
    public Task HandleAsync(
        SpecCommand command, string userId, string channelId, string threadId,
        string platform, CancellationToken ct) => command switch
    {
        SpecOpenCommand open => HandleOpenAsync(
            open.Project, userId, channelId, threadId, platform, ct, open.Ticket, open.Origin),
        _ => throw new InvalidOperationException($"Unhandled spec command {command.GetType().Name}"),
    };

    private async Task HandleOpenAsync(
        string? project, string userId, string channelId, string threadId,
        string platform, CancellationToken ct, TicketBinding? ticket, string origin)
    {
        var existing = await sessions.GetOpenByThreadAsync(platform, threadId, ct);
        if (existing is not null)
        {
            await messenger.SendAsync(platform, channelId, threadId, composer.ComposeAlreadyOpen(existing), ct);
            return;
        }

        // 2026-12-06-d153c: only the page opens a conversation, and its first MESSAGE opens it — an opened line would
        // arrive after the operator's description, so none is sent. The page may open the installation's own
        // conversation (2026-11-17-f3a8a); its admission decided who.
        var resolution = scopeResolver.Resolve(project, installation: true);
        if (resolution is ScopeResolved resolved)
        {
            await sessions.OpenAsync(platform, channelId, threadId, userId, resolved.Scope, ct, ticket, origin);
            return;
        }

        var reply = resolution switch
        {
            ScopeChoiceRequired choice => composer.ComposeChoiceRequired(choice.Projects),
            ScopeUnknownProject unknown => composer.ComposeUnknownProject(unknown.Requested, unknown.Projects),
            var other => throw new InvalidOperationException($"Unhandled scope resolution {other.GetType().Name}"),
        };
        await messenger.SendAsync(platform, channelId, threadId, reply, ct);
    }
}
