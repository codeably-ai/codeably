using System.Text.RegularExpressions;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs.Publish;

/// <summary>
/// 2026-12-07-77d3c: what Publish refuses before it writes a revision, read off the rows — a PoC that is not live, whose
/// delete is pending, that has no address of its own or expired (as an update import); an address other than the PoC's
/// own (its address is fixed once taken; a drafting PoC of 77d3f took it at shape, so the field is refused for it too); a
/// commit that is not a hex sha, or that the PoC already runs. The folder-only rule and an unnamed branch head need git,
/// which the server does not hold: the run's intake applies them and records a refused revision, as a ZIP's rules do.
/// </summary>
internal static partial class PocPublishRule
{
    public static PocRefusal? WhyNot(Poc poc, PocPublishRequest request, DateTimeOffset? expiredOn, string? runningCommit)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(request);
        if (!PocStates.IsLive(poc.State)) return PocImportRefusals.NotLive(poc);
        if (Acts.PocActSubjects.Map(poc).IsDeletePending) return PocImportRefusals.DeletePending(poc);
        if (poc.LiveName is null) return PocRefusal.Conflict(PocImportChoice.NoAddress(poc));
        if (expiredOn is { } expired) return PocRefusal.Conflict($"'{poc.Name}' expired on {expired:yyyy-MM-dd}; extend it before publishing a new version.");
        if (request.Address is { Length: > 0 } address && !string.Equals(address.Trim(), poc.LiveName, StringComparison.OrdinalIgnoreCase))
            return PocRefusal.BadRequest($"'{poc.Name}' is published at '{poc.LiveName}'; Publish keeps that address. Change it under Name and address.");
        if (request.Commit is not { Length: > 0 } commit) return null;
        if (!Sha().IsMatch(commit)) return PocRefusal.BadRequest($"'{commit}' is not a commit sha (7 to 64 hex digits).");
        return runningCommit is not null && runningCommit.StartsWith(commit, StringComparison.OrdinalIgnoreCase)
            ? PocRefusal.Conflict($"'{poc.Name}' already runs commit {runningCommit}; nothing changed to publish.")
            : null;
    }

    [GeneratedRegex("^[0-9a-fA-F]{7,64}$")]
    private static partial Regex Sha();
}
