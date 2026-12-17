namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: one entry of a commit's tree under the PoC's folder, as 'git ls-tree -r -l' lists it — its
/// mode, its size in bytes (-1 for a submodule, which has none) and its path from the repository root.</summary>
public sealed record PocBranchEntry(string Mode, long Size, string Path)
{
    private const string RegularFile = "100644"; // not a limit: git's mode of a plain file
    private const string ExecutableFile = "100755"; // not a limit: git's mode of an executable file

    public bool IsFile => IsFileMode(Mode);

    /// <summary>2026-12-17-5712: whether git's <paramref name="mode"/> is a plain or an executable file.</summary>
    public static bool IsFileMode(string mode) => mode is RegularFile or ExecutableFile;
}
