using System.Text.RegularExpressions;
using FluentAssertions;

namespace AgentSmith.Tests.Architecture;

/// <summary>
/// 2026-12-06-d153c: every spec-dialog session is the dashboard's — a Slack or Teams thread is only a window onto one —
/// so no class under Services/SpecDialog asks which platform a session is on. Naming a platform as a lookup argument
/// stays; comparing a platform value with one does not. SpecDialogMarkup, which picks a dialect, is the one
/// exception.
/// </summary>
public sealed class SpecDialogPlatformBranchRuleTests
{
    private static readonly Regex Forbidden = new(
        @"DialogTarget\.IsDashboard"
        + @"|(==|!=|\bis)\s*(DispatcherDefaults\.)?Platform(Dashboard|Slack|Teams)\b"
        + @"|\b(DispatcherDefaults\.)?Platform(Dashboard|Slack|Teams)\s*(==|!=)"
        + @"|string\.Equals\([^;]*Platform(Dashboard|Slack|Teams)"
        + @"|Platform\s*:\s*(DispatcherDefaults\.)?Platform(Dashboard|Slack|Teams)"
        + @"|[Pp]latform\s*(==|!=)\s*""(slack|teams|dashboard)""",
        RegexOptions.Compiled);

    private static readonly string[] Exempt = ["SpecDialogMarkup.cs"];

    private static string SpecDialogRoot =>
        Path.Combine(ArchitectureSources.BackendRoot, "AgentSmith.Server", "Services", "SpecDialog");

    [Fact]
    public void SpecDialogCode_NeverBranchesOnTheDashboardPlatform()
    {
        var offenders = Directory.EnumerateFiles(SpecDialogRoot, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Exempt.Contains(Path.GetFileName(file)))
            .SelectMany(file => File.ReadLines(file).Select((line, i) => (file, line, number: i + 1)))
            .Where(l => !l.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && Forbidden.IsMatch(l.line))
            .Select(l => $"{Path.GetRelativePath(ArchitectureSources.BackendRoot, l.file)}:{l.number}: {l.line.Trim()}")
            .ToList();

        Directory.Exists(SpecDialogRoot).Should().BeTrue();
        offenders.Should().BeEmpty("no spec-dialog session lives on a chat platform any more");
    }

    [Theory]
    [InlineData("        if (DialogTarget.IsDashboard(state)) return;")]
    [InlineData("            if (platform != DispatcherDefaults.PlatformDashboard)")]
    [InlineData("        if (mirror is not null && platform == DispatcherDefaults.PlatformDashboard)")]
    [InlineData("            && string.Equals(platform, DispatcherDefaults.PlatformDashboard, StringComparison.OrdinalIgnoreCase)")]
    [InlineData("        return session is { IsOpen: true, Platform: DispatcherDefaults.PlatformDashboard };")]
    [InlineData("        if (state.Platform == DispatcherDefaults.PlatformSlack) return;")]
    [InlineData("        if (platform != \"teams\") return;")]
    public void Rule_HasTeeth_EachShapeMatches(string line) => Forbidden.IsMatch(line).Should().BeTrue();

    [Theory]
    [InlineData("    private const string Platform = DispatcherDefaults.PlatformDashboard;")]
    [InlineData("        var open = await sessions.GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct);")]
    public void Rule_LeavesLookupArgumentsAlone(string line) => Forbidden.IsMatch(line).Should().BeFalse();
}
