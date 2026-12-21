using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>
/// 2026-12-21-09b1b: the admin inbox of mailbox access requests (connections.write) — every request, open first, with its
/// steps; Done sets the state only (the admin ran the steps outside codeably), Decline closes it, each with an optional
/// note. The requester reads their own requests' state and note on Your connections.
/// </summary>
internal sealed class ConnectionRequestInbox(ConnectionAccessRequestRepository requests, TimeProvider clock)
{
    public async Task<object> ListAsync(CancellationToken ct)
    {
        var all = await requests.AllAsync(ct);
        return new { open = all.Count(r => r.State == ConnectionAccessRequestStates.Open), requests = all.Select(View).ToList() };
    }

    public async Task<IReadOnlyList<ConnectionAccessRequestView>> OwnAsync(ClaimsPrincipal user, CancellationToken ct) =>
        [.. (await requests.OfAsync(SpecDialogOwnership.PrincipalOf(user), ct)).Select(View)];

    /// <summary>Answers an open request; false when it is not there or already answered.</summary>
    public Task<bool> AnswerAsync(ClaimsPrincipal user, long id, string state, ConnectionAccessAnswer? answer, CancellationToken ct)
    {
        var note = string.IsNullOrWhiteSpace(answer?.Note) ? null : answer.Note.Trim();
        var by = AnsweredBy(user);
        return requests.AnswerAsync(id, state, note, by, clock.GetUtcNow().UtcTicks, ct);
    }

    private static string AnsweredBy(ClaimsPrincipal user) =>
        Pocs.Audience.PocAudienceText.Fitted(ConnectionGrants.OwnerOf(user).Name);

    private static ConnectionAccessRequestView View(ConnectionAccessRequest r) => new(
        r.Id, r.Connection, r.Mailbox, r.Name, r.PocId, r.Steps, r.State, r.Note, r.AnsweredBy,
        new DateTimeOffset(r.AtTicks, TimeSpan.Zero), r.AnsweredAtTicks is { } at ? new DateTimeOffset(at, TimeSpan.Zero) : null);
}
