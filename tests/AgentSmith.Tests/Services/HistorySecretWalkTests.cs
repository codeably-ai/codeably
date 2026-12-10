using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Services.Security;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;

namespace AgentSmith.Tests.Services;

/// <summary>
/// 2026-12-10-0e50d: a history secret is reported at the OLDEST commit that added it, with that commit's date and its
/// age at scan time; a bounded walk makes the age a lower bound.
/// </summary>
public sealed class HistorySecretWalkTests
{
    private static readonly DateTimeOffset Now = new(2025, 2, 4, 0, 0, 0, TimeSpan.Zero);
    private readonly HistorySecretWalk _walk = new(new GitDiffSecretMatcher(), new JwtLifetimeReader());

    [Fact]
    public void Walk_SecretAddedTwice_ReportsOldestCommitWithAge()
    {
        var commits = new[] { Commit("new", Now.AddDays(-10)), Commit("old", Now.AddDays(-400)) };

        var finding = _walk.Walk(commits, [Secret()], [], Now, truncated: false).Should().ContainSingle().Subject;

        finding.CommitHash.Should().Be("old");
        finding.Age!.AgeDays.Should().Be(400);
        finding.Facts().Should().Contain("400 days ago").And.NotContain("at least");
    }

    [Fact]
    public void Walk_TruncatedWalk_AgeIsALowerBound()
    {
        var finding = _walk.Walk([Commit("old", Now.AddDays(-400))], [Secret()], [], Now, truncated: true).Single();

        finding.Age!.Describe().Should().EndWith("at least 400 days ago");
    }

    [Fact]
    public void Walk_JwtInHistory_CarriesItsLifetime()
    {
        var jwt = FakeJwt.With("{\"iat\":1704067200}");
        var commit = new HistoryCommit("c1", Now, [("a.cs", $"@@ -0,0 +1 @@\n+var t = \"{jwt}\";\n")]);

        var finding = _walk.Walk([commit], [Jwt()], [], Now, truncated: false).Single();

        finding.Token!.Describe().Should().Be("JWT issued 2024-01-01, expires never");
        finding.MatchedText.Should().NotBe(jwt, "the recorded text stays masked");
    }

    private static HistoryCommit Commit(string sha, DateTimeOffset at) =>
        new(sha, at, [("app/settings.json", "@@ -0,0 +1 @@\n+key = AKIAIOSFODNN7EXAMPLE\n")]);

    private static CompiledPattern Secret() => Compile("aws-access-key", "AKIA[0-9A-Z]{16}");
    private static CompiledPattern Jwt() =>
        Compile("jwt-token", "eyJ[A-Za-z0-9_-]{10,}\\.eyJ[A-Za-z0-9_-]{10,}\\.[A-Za-z0-9_-]{10,}");

    private static CompiledPattern Compile(string id, string regex) =>
        new(new Regex(regex), new PatternDefinition(id, "secrets", regex, "high", 7, id, "test pattern", null));
}
