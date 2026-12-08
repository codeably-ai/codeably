using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: lists the PoC folder of a build sandbox as size, sha256 and path per file, leaving out what npm, git
/// and a build generate and the marker the checkout writes — what a publish diffs against its snapshot.
/// </summary>
public sealed class PocBuildManifest
{
    private const string Script = """
        cd "$1" 2>/dev/null || { echo "end 0"; exit 0; }
        n=0
        find . -type f ! -path './node_modules/*' ! -path './.git/*' ! -path './dist/*' ! -name "$2" ! -name "$3" | sort | while IFS= read -r f; do
          printf '%s %s %s\n' "$(wc -c < "$f" | tr -d ' ')" "$(sha256sum "$f" | cut -d' ' -f1)" "${f#./}"
        done
        echo "end"
        """;

    public async Task<IReadOnlyList<PocBuildEntry>> ReadAsync(ISandbox sandbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        var step = new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh",
            Args: ["-c", Script, "sh", PocBuildPaths.Root, Sandbox.ReferenceSetMaterialiser.Marker, Sandbox.ReferenceSetMaterialiser.RetiredMarker]);
        var result = await sandbox.RunStepAsync(step, null, ct);
        var lines = (result.OutputContent ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (result.ExitCode != 0 || lines.Length == 0 || !lines[^1].Trim().StartsWith("end", StringComparison.Ordinal))
            throw new InvalidOperationException($"Listing {PocBuildPaths.Root} failed (exit {result.ExitCode}): {(result.ErrorMessage ?? "the output was cut").Trim()}");
        return [.. lines[..^1].Select(Parse)];
    }

    private static PocBuildEntry Parse(string line)
    {
        var parts = line.Split(' ', 3);
        return new PocBuildEntry(parts[2], long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), parts[1]);
    }
}
