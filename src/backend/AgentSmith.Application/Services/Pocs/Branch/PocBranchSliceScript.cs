using AgentSmith.Domain.Entities;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: the Run step that reads slices of checked-out files in one sandbox call — bytes, not text, so a binary
/// reaches the intake's binary rule as a ZIP's would. Path, offset and length travel as positional arguments to 'sh -c',
/// never inside the script; each slice becomes one line '&lt;index&gt; &lt;base64&gt;' (wrapping removed, which GNU, BSD and
/// busybox accept) and the script ends with 'end &lt;count&gt;'. <see cref="RawBudget"/> keeps one step's output under the
/// sandbox's capture cap (<see cref="SizeLimits.RunStepCapturedStdoutMaxChars"/>).
/// </summary>
public sealed class PocBranchSliceScript
{
    /// <summary>Raw bytes per step: base64 grows them by a third, and the index lines need a little room.</summary>
    public const long RawBudget = (SizeLimits.RunStepCapturedStdoutMaxChars - 50_000) / 4 * 3; // not a limit: derived from the sandbox's capture cap, it only splits the read

    /// <summary>Slices per step: a few hundred keep the command line far below any ARG_MAX.</summary>
    public const int MaxSlices = 300; // not a limit: splits the read into more steps, nothing is refused

    private const string Script = """
        i=0
        while [ $# -ge 3 ]; do
          printf '%s ' "$i"
          tail -c +$(($2 + 1)) "$1" | head -c "$3" | base64 | tr -d '\n'
          printf '\n'
          i=$((i + 1)); shift 3
        done
        echo "end $i"
        """;

    public Step For(IReadOnlyList<PocBranchSlice> slices)
    {
        ArgumentNullException.ThrowIfNull(slices);
        return new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh",
            Args: ["-c", Script, "sh", .. slices.SelectMany(s => new[] { s.Path, Number(s.Offset), Number(s.Length) })]);
    }

    private static string Number(long value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
