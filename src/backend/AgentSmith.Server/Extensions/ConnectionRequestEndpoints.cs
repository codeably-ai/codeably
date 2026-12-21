using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Connections.Requests;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-21-09b1b: mailbox access requests. A person asks on identity.read, which every signed-in person holds, from the
/// browser only (a personal or chat-issued token is refused), and gets the same 202 whatever became of it; they read their
/// own requests. The admin inbox — list, Done, Decline — is connections.write. No tracker or repository is written: a
/// server-written row, like PocAccessRequests.
/// </summary>
internal static class ConnectionRequestEndpoints
{
    private const string Own = "/api/identity/connections";
    private const string Inbox = "/api/connections/requests";
    private const string BrowserOnly = "Request access is asked with your own browser sign-in; a personal access token cannot ask it.";

    internal static WebApplication MapConnectionRequestEndpoints(this WebApplication app)
    {
        app.MapPost(Own + "/{connection}/requests", AskAsync).Needs(Permissions.IdentityRead);
        app.MapGet(Own + "/requests", async (ClaimsPrincipal user, ConnectionRequestInbox inbox, CancellationToken ct) =>
            Results.Ok(await inbox.OwnAsync(user, ct))).Needs(Permissions.IdentityRead);
        app.MapGet(Inbox, async (ConnectionRequestInbox inbox, CancellationToken ct) => Results.Ok(await inbox.ListAsync(ct)))
            .Needs(Permissions.ConnectionsWrite);
        app.MapPost(Inbox + "/{id:long}/done", (long id, ConnectionAccessAnswer? answer, ClaimsPrincipal user, ConnectionRequestInbox inbox, CancellationToken ct) =>
            AnswerAsync(inbox, user, id, ConnectionAccessRequestStates.Done, answer, ct)).Needs(Permissions.ConnectionsWrite);
        app.MapPost(Inbox + "/{id:long}/decline", (long id, ConnectionAccessAnswer? answer, ClaimsPrincipal user, ConnectionRequestInbox inbox, CancellationToken ct) =>
            AnswerAsync(inbox, user, id, ConnectionAccessRequestStates.Declined, answer, ct)).Needs(Permissions.ConnectionsWrite);
        return app;
    }

    internal static async Task<IResult> AskAsync(
        string connection, ConnectionAccessAsk? ask, HttpContext http, ConnectionRequestFiling filing, CancellationToken ct)
    {
        if (http.User.PersonalTokenId() is not null || PresentedCredential.Read(http)?.IsIssuedHere == true)
            return Results.Text(BrowserOnly, "text/plain", statusCode: StatusCodes.Status403Forbidden);
        await filing.FileAsync(http.User, connection, ask, ct);
        return Results.Accepted();
    }

    private static async Task<IResult> AnswerAsync(
        ConnectionRequestInbox inbox, ClaimsPrincipal user, long id, string state, ConnectionAccessAnswer? answer, CancellationToken ct) =>
        await inbox.AnswerAsync(user, id, state, answer, ct) ? Results.NoContent() : Results.NotFound();
}
