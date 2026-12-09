using System.Globalization;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: the PoC folder's tree at a commit, listed with sizes and NUL-separated (so no name is quoted), and
/// held to the bounds an upload meets before a byte is read: pocs.archive.max_entries files, max_file_mb each and
/// max_unpacked_mb together; a link or a submodule is refused as a ZIP's symlink is.
/// 2026-12-09-cfec: the listing carries the repo's credential — its sizes are the blobs' sizes, and in the blob-less clone
/// git fetches each blob from the host to read one, so without it a hosted repo answers 'could not read Username'.
/// </summary>
public sealed class PocBranchTree(PocGit git)
{
    private const long Megabyte = 1024L * 1024; // not a limit: the unit the pocs.archive keys are given in

    public async Task<IReadOnlyList<PocBranchEntry>> ListAsync(ISandbox sandbox, PocBranchPlace place, string sha, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        var listed = await git.RunAsync(sandbox, $"Listing '{place.Folder}' at {sha}",
            ["ls-tree", "-r", "-l", "-z", sha, "--", place.Folder.TrimEnd('/') + "/"], ct, place.Repo);
        return [.. listed.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(Parse)];
    }

    /// <summary>The rule an upload of these entries would break, or null.</summary>
    public PocRuleRefusal? RefusalOf(IReadOnlyList<PocBranchEntry> entries, PocArchiveLimits limits)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(limits);
        if (entries.FirstOrDefault(e => !e.IsFile) is { } odd)
            return new(PocArchiveChecks.Kinds, $"'{odd.Path}' is a {(odd.Mode == "160000" ? "submodule" : "symbolic link")}, not a regular file; "
                + "a PoC's source holds files and folders only, because a link can reach outside it.");
        if (entries.Count > limits.MaxEntries)
            return Bounds($"the folder holds {entries.Count} files, more than {limits.MaxEntries} ({PocArchiveLimits.MaxEntriesKey})");
        if (entries.FirstOrDefault(e => e.Size > limits.MaxFileMb * Megabyte) is { } large)
            return Bounds($"'{large.Path}' is {large.Size} bytes, more than {limits.MaxFileMb} MB ({PocArchiveLimits.MaxFileMbKey})");
        var total = entries.Sum(e => e.Size);
        return total > limits.MaxUnpackedMb * Megabyte
            ? Bounds($"the folder holds {total} bytes, more than {limits.MaxUnpackedMb} MB ({PocArchiveLimits.MaxUnpackedMbKey})")
            : null;
    }

    private static PocRuleRefusal Bounds(string reason) => new(PocArchiveChecks.Bounds, reason);

    // '<mode> <type> <object> <size>\t<path>'; the size is right-aligned with spaces, '-' for a submodule.
    private static PocBranchEntry Parse(string line)
    {
        var tab = line.IndexOf('\t', StringComparison.Ordinal);
        var fields = line[..tab].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var size = long.TryParse(fields[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) ? bytes : -1;
        return new PocBranchEntry(fields[0], size, line[(tab + 1)..]);
    }
}
