namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: <see cref="Length"/> bytes of a checked-out file from <see cref="Offset"/> — a whole small
/// file, or one piece of a file larger than one sandbox step's output carries.</summary>
public sealed record PocBranchSlice(string Path, long Offset, long Length);
