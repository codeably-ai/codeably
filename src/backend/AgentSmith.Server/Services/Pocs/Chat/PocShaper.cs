using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: shape_poc's server half, acting as the person whose message runs the turn. A conversation with no PoC
/// creates one through the import's own checks (<see cref="PocImportChoice.NewAsync"/>: title, address free, the
/// per-person limit, the poc- project provisioned), in state drafting with its data and sign-in, and binds it. A
/// conversation that shaped one changes its data and sign-in only. 2026-12-20-7534a: codeably's guard signs every PoC's viewers in,
/// so company sign-in is never refused; the POC_SIGN_IN variable is no longer written (the guarded chart sets it, 2026-12-21-0b32)
/// and a stored one is dropped, so no unguarded PoC trusts identity headers.
/// </summary>
internal sealed class PocShaper(
    PocChatPosters posters, IPocChatStore chats, PocImportChoice choice, PocRepository pocs, PocActAccess access,
    PocDraftRepository drafts, TicketProjects projects) : IPocShaper
{
    public async Task<PocShapeAnswer> ShapeAsync(PocShapeOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (posters.Of(order.ConversationId) is not { } user)
            return PocShapeAnswer.Refused("this server does not know who sent the message; send it again.");
        var config = projects.Config().Pocs;
        if (await chats.PocOfAsync(order.ConversationId, ct) is { } bound) return await ReshapeAsync(user, bound, order, config, ct);
        var (target, noTarget) = PocTargetChoice.Of(config, order.Target);
        if (target is null) return PocShapeAnswer.Refused(noTarget!);
        var request = new PocImportRequest("new", target.Name, order.Title, order.Address, null, false);
        var (poc, refusal) = await choice.NewAsync(user, request, target, config, ct, PocStates.Drafting);
        if (poc is null) return PocShapeAnswer.Refused(refusal!.Reason.Length > 0 ? refusal.Reason : "the PoC could not be created");
        await drafts.ShapeAsync(poc.Id, PocStates.Drafting, order.DatabaseKind, WithoutSignInVariable(poc.PlainVariablesJson), ct);
        await chats.BindAsync(order.ConversationId, poc.Id, ct);
        return new PocShapeAnswer(poc.Id, true, $"'{poc.Title}' is created as a draft, {poc.Name}, at the address {poc.Address}.");
    }

    private async Task<PocShapeAnswer> ReshapeAsync(System.Security.Claims.ClaimsPrincipal user, long pocId, PocShapeOrder order, PocsConfig config, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc || !access.MayAct(user, poc)) return PocShapeAnswer.Refused("this conversation's PoC is not yours to change.");
        if (!Same(order.Title, poc.Title) || !Same(order.Address, poc.Address))
            return PocShapeAnswer.Refused($"'{poc.Title}' exists; its title, address and look stay. shape_poc now changes its data and sign-in only.");
        await drafts.ShapeAsync(poc.Id, poc.State, order.DatabaseKind, WithoutSignInVariable(poc.PlainVariablesJson), ct);
        return new PocShapeAnswer(poc.Id, false, $"'{poc.Title}' keeps its data in {order.DatabaseKind} and {(order.SignIn ? "shows who signed in" : "does not ask who signed in")}.");
    }

    private static bool Same(string asked, string held) =>
        string.IsNullOrWhiteSpace(asked) || string.Equals(asked.Trim(), held, StringComparison.Ordinal);

    // Every plain variable kept but the sign-in one, which the guarded chart sets.
    private static string? WithoutSignInVariable(string? json) =>
        PocPlainVariables.ToJson(PocPlainVariables.Parse(json).Where(v => v.Name != PocShapeChoices.SignInVariable));
}
