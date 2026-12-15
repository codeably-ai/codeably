using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Rollouts;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>
/// 2026-12-15-1de8d: a revision's ZIP as it was uploaded, for whoever may act on the PoC (a blocked revision may hold a
/// secret, so a global reader is refused 403). An upload the purge removed answers 410 naming pocs.blocked_retention_days,
/// a branch revision 409; both carry the revision's source commit link when the source repo has a web address.
/// </summary>
internal sealed class PocRevisionArchive(
    PocRepository pocs, PocScanRepository revisions, PocActAccess access, PocUploadStore uploads, TicketProjects projects,
    PocTargetRepos repos)
{
    public async Task<PocRevisionArchiveAnswer> ReadAsync(ClaimsPrincipal user, long pocId, int n, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc || !access.MayRead(user, poc)) return PocRevisionArchiveAnswer.NotFound;
        if (!access.MayAct(user, poc)) return PocRevisionArchiveAnswer.Refused(StatusCodes.Status403Forbidden,
            $"Only a maker of '{poc.Name}' or a holder of pocs.admin downloads its revisions: a blocked one may hold a secret.");
        if (await revisions.RowAsync(pocId, n, ct) is not { Row: var row }) return PocRevisionArchiveAnswer.NotFound;
        var config = projects.Config();
        var target = config.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
        var commitUrl = target is null ? null : PocRolloutReader.CommitUrl(repos.Source(config, target).Repo?.Url, row.CommitSha);
        if (PocRevisionSources.IsBranch(row.Source))
            return PocRevisionArchiveAnswer.Refused(StatusCodes.Status409Conflict,
                $"Revision {n} was published from the PoC's branch, not uploaded; its files are the commit.", commitUrl);
        if (await uploads.ReadAsync(row.UploadSession, row.UploadId, ct) is { } upload)
            return new PocRevisionArchiveAnswer(StatusCodes.Status200OK, null, null, upload.Archive, $"{poc.Name}-r{n}.zip");
        return PocRevisionArchiveAnswer.Refused(StatusCodes.Status410Gone,
            $"The upload of revision {n} was purged after {config.Pocs.BlockedRetentionDays} days ({PocsConfig.BlockedRetentionDaysKey})"
            + (commitUrl is null ? "; nothing of it is kept." : "; its files are kept as the commit."), commitUrl);
    }
}

/// <summary>2026-12-15-1de8d: the ZIP and its file name, or the status and sentence — and the commit link — that say why not.</summary>
internal sealed record PocRevisionArchiveAnswer(int Status, string? Reason, string? CommitUrl, byte[]? Archive = null, string? FileName = null)
{
    public static PocRevisionArchiveAnswer NotFound { get; } = new(StatusCodes.Status404NotFound, null, null);

    public static PocRevisionArchiveAnswer Refused(int status, string reason, string? commitUrl = null) => new(status, reason, commitUrl);

    public IResult Answer() => this switch
    {
        { Archive: { } zip } => Results.File(zip, "application/zip", FileName),
        { Reason: null } => Results.StatusCode(Status),
        _ => Results.Json(new { reason = Reason, commitUrl = CommitUrl }, statusCode: Status),
    };
}
