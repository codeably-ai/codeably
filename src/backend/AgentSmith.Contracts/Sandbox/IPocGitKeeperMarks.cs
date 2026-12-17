namespace AgentSmith.Contracts.Sandbox;

/// <summary>
/// 2026-12-17-3524a: the mark a server's PoC git keeper renews for the sandbox it keeps, per job id, in the store every
/// replica shares. A reaper spares a keeper-labelled sandbox while its mark is live: the register that holds the sandbox
/// is process-local, so the reapers' rail is this shared mark, as a held conversation's is a shared row.
/// </summary>
public interface IPocGitKeeperMarks
{
    /// <summary>How often a keeper renews its mark, and how long a reaper spares a sandbox whose mark has gone missing.</summary>
    static TimeSpan RefreshEvery { get; } = TimeSpan.FromMinutes(1); // not a limit: a renewal cadence, bounding no input

    /// <summary>How long a mark lives without renewal: a server that died leaves no mark after it.</summary>
    static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(3); // not a limit: three renewals, so one missed write loses nothing

    /// <summary>Sets or renews the mark of <paramref name="jobId"/> for <see cref="Lifetime"/>.</summary>
    Task MarkAsync(string jobId, CancellationToken cancellationToken);

    /// <summary>Removes the mark of a sandbox the keeper removed or lost.</summary>
    Task ClearAsync(string jobId, CancellationToken cancellationToken);

    /// <summary>Which of <paramref name="jobIds"/> carry a live mark. Throws when the store cannot be read.</summary>
    Task<IReadOnlySet<string>> LiveAsync(IReadOnlyCollection<string> jobIds, CancellationToken cancellationToken);
}
