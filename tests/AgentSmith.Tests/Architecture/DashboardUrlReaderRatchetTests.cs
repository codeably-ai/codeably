using System.Text.RegularExpressions;
using FluentAssertions;

namespace AgentSmith.Tests.Architecture;

/// <summary>2026-12-21-4b12: dialogue.dashboard_url has one reader, DashboardAddress, which also applies its
/// CODEABLY_DASHBOARD_ORIGIN fallback; a class reading the property itself would skip the fallback.</summary>
public sealed partial class DashboardUrlReaderRatchetTests
{
    private const string Resolver = "AgentSmith.Application/Services/Dialogue/DashboardAddress.cs";

    [Fact]
    public void DashboardUrl_IsReadOnlyByTheResolver()
    {
        var readers = ArchitectureSources.HandWrittenBackendFiles()
            .Where(p => Read().IsMatch(File.ReadAllText(p)))
            .Select(p => Path.GetRelativePath(ArchitectureSources.BackendRoot, p).Replace('\\', '/'))
            .ToList();

        readers.Should().Equal([Resolver], "every other reader goes through DashboardAddress");
    }

    // A member access .DashboardUrl, except the guard's own value (PocGuardValues.DashboardUrl).
    [GeneratedRegex(@"(?<!Guard)\.DashboardUrl\b")]
    private static partial Regex Read();
}
