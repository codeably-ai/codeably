using AgentSmith.Infrastructure.Services.Security;
using FluentAssertions;

namespace AgentSmith.Tests.Services;

/// <summary>2026-12-10-0e50d: each commit of the history walk carries its commit date.</summary>
public sealed class GitHistoryLogTests
{
    [Fact]
    public void Parse_CommitWithDateAndDiff_ReadsShaDateAndFile()
    {
        const string raw = "__COMMIT__\nabc1234\n2024-01-01T10:00:00+01:00\n\n"
            + "diff --git a/app/settings.json b/app/settings.json\n@@ -0,0 +1 @@\n+\"key\": \"x\"\n";

        var commit = new GitHistoryLog().Parse(raw).Should().ContainSingle().Subject;

        commit.Sha.Should().Be("abc1234");
        commit.CommittedAt.Should().Be(new DateTimeOffset(2024, 1, 1, 10, 0, 0, TimeSpan.FromHours(1)));
        commit.Changes.Should().ContainSingle().Which.File.Should().Be("app/settings.json");
    }
}
