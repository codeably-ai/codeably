using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: reads the checked-out files of a PoC folder as bytes, in as few sandbox steps as the output cap
/// allows — the sizes are known from the tree, so the steps are planned before the first one runs: small files share a
/// step, a large one is read in slices. A step that fails, ends without its 'end' line or answers a slice of the wrong
/// length throws, naming the file: what is checked must be exactly what git holds.
/// </summary>
public sealed class PocBranchBytes(PocBranchSliceScript script)
{
    public async Task<IReadOnlyList<ReferenceSetFile>> ReadAsync(
        ISandbox sandbox, string folder, IReadOnlyList<PocBranchEntry> entries, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        ArgumentNullException.ThrowIfNull(entries);
        var buffers = entries.ToDictionary(e => e.Path, e => new MemoryStream(), StringComparer.Ordinal);
        foreach (var step in Plan(entries))
            await ReadStepAsync(sandbox, step, buffers, ct);
        var prefix = folder.TrimEnd('/') is { Length: > 0 } inner ? inner.Length + 1 : 0; // 2026-12-20-7534j: the root has no prefix
        return [.. entries.Select(e => new ReferenceSetFile(e.Path[prefix..], buffers[e.Path].ToArray()))];
    }

    private async Task ReadStepAsync(ISandbox sandbox, List<PocBranchSlice> step, Dictionary<string, MemoryStream> buffers, CancellationToken ct)
    {
        var result = await sandbox.RunStepAsync(script.For(step), null, ct);
        var lines = (result.OutputContent ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (result.ExitCode != 0 || lines.Length != step.Count + 1 || lines[^1].Trim() != $"end {step.Count}")
            throw new InvalidOperationException($"Reading '{step[0].Path}' and {step.Count - 1} more file(s) failed (exit {result.ExitCode}): "
                + (result.ErrorMessage ?? "the output was cut").Trim());
        for (var i = 0; i < step.Count; i++)
        {
            var bytes = Convert.FromBase64String(Payload(lines[i]));
            if (bytes.LongLength != step[i].Length)
                throw new InvalidOperationException($"'{step[i].Path}' read {bytes.LongLength} bytes at {step[i].Offset}, not the {step[i].Length} git lists");
            buffers[step[i].Path].Write(bytes);
        }
    }

    // '<index> <base64>'; an empty slice prints the index and its space only.
    private static string Payload(string line) => line.IndexOf(' ', StringComparison.Ordinal) is var space and >= 0 ? line[(space + 1)..].Trim() : string.Empty;

    /// <summary>The steps, each a list of slices whose raw bytes stay within <see cref="PocBranchSliceScript.RawBudget"/>.</summary>
    public static IReadOnlyList<List<PocBranchSlice>> Plan(IReadOnlyList<PocBranchEntry> entries)
    {
        var (steps, current, used) = (new List<List<PocBranchSlice>>(), new List<PocBranchSlice>(), 0L);
        foreach (var slice in entries.SelectMany(Slices))
        {
            if (current.Count > 0 && (used + slice.Length > PocBranchSliceScript.RawBudget || current.Count == PocBranchSliceScript.MaxSlices))
                (steps, current, used) = ([.. steps, current], [], 0L);
            current.Add(slice);
            used += slice.Length;
        }
        return current.Count > 0 ? [.. steps, current] : steps;
    }

    private static IEnumerable<PocBranchSlice> Slices(PocBranchEntry entry)
    {
        var offset = 0L;
        do
        {
            var length = Math.Min(PocBranchSliceScript.RawBudget, entry.Size - offset);
            yield return new PocBranchSlice(entry.Path, offset, length);
            offset += length;
        }
        while (offset < entry.Size);
    }
}
