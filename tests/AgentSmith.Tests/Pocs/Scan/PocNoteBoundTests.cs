using AgentSmith.Application.Services.Pocs.Scan;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>
/// 2026-12-16-9803: a rule's notes past pocs.scan.notes_per_rule fold into one note that counts them, so a verdict stays
/// small however many matches an upload raises. Blocks and the scans' own notes (a pattern timeout) are never folded.
/// One input matrix: 30 notes of one rule over 3 files, 2 of another, one timeout note of the first rule, one block.
/// </summary>
public sealed class PocNoteBoundTests
{
    private static readonly PocBlockRules Rules = new(new PocSecretRule(new PocFindingIds()), new PocVulnerabilityRule(new PocFindingIds()), new PocFindingIds());

    [Fact]
    public void Decide_BoundAboveEveryRule_KeepsEveryNoteInScanOrder()
    {
        var verdict = Decide(new PocScanConfig { NotesPerRule = 1000 });

        verdict.Blocks.Should().ContainSingle();
        verdict.Notes.Should().HaveCount(33);
        verdict.Notes.Select(n => n.RuleId).Should().Equal(
            ["internal-ip-access", "sql-string-concat", .. Enumerable.Repeat("internal-ip-access", 15), "sql-string-concat", .. Enumerable.Repeat("internal-ip-access", 15)]);
    }

    [Fact]
    public void Decide_NotesPastBound_FoldIntoOneNotePerRule()
    {
        var verdict = Decide(new PocScanConfig { NotesPerRule = 20 });

        var ip = verdict.Notes.Where(n => n.RuleId == "internal-ip-access" && n.Title != Timeout.Title).ToList();
        ip.Should().HaveCount(21);
        var fold = ip[^1];
        fold.Id.Should().Be(new PocFindingIds().Note("fold|internal-ip-access"));
        fold.Title.Should().Be("10 more 'internal-ip-access' note(s) in 3 file(s), not listed");
        fold.Detail.Should().Contain("pocs.scan.notes_per_rule is 20").And.Contain("readable and small");
        verdict.Notes.Count(n => n.RuleId == "sql-string-concat").Should().Be(2);
    }

    [Fact]
    public void Decide_NotesWithinBound_Unchanged()
    {
        var bounded = Decide(new PocScanConfig { NotesPerRule = 31 });

        bounded.Notes.Should().Equal(Decide(new PocScanConfig { NotesPerRule = 1000 }).Notes);
    }

    [Fact]
    public void Decide_BlocksPastBound_AllKept()
    {
        var hits = Enumerable.Range(1, 5).Select(i => Hit("aws-access-key", "critical", 9, "secrets", $"src/k{i}.py")).ToList();

        var verdict = Rules.Decide(hits, [], [], new PocScanConfig { NotesPerRule = 1 });

        verdict.Blocks.Should().HaveCount(5);
        verdict.Notes.Should().BeEmpty();
    }

    [Fact]
    public void Decide_TimeoutNotesPastBound_AllKept()
    {
        var verdict = Decide(new PocScanConfig { NotesPerRule = 1 });

        verdict.Notes.Should().ContainSingle(n => n.Id == Timeout.Id);
    }

    private static readonly PocScanFinding Timeout = new("note:timeout", PocScanFindingKinds.Note, "internal-ip-access",
        "dist/big.js", null, "Pattern 'internal-ip-access' timed out on dist/big.js", "skipped", null, null, []);

    private static PocScanVerdict Decide(PocScanConfig config)
    {
        var hits = new List<PocPatternHit>();
        for (var i = 0; i < 30; i++)
        {
            hits.Add(Hit("internal-ip-access", "medium", 5, "ssrf", $"assets/flag{i % 3}.svg", i + 1));
            if (i % 15 == 0) hits.Add(Hit("sql-string-concat", "medium", 5, "injection", "src/db.ts", i + 1));
        }
        hits.Add(Hit("aws-access-key", "critical", 9));
        return Rules.Decide(hits, [], [Timeout], config);
    }

    private static PocPatternHit Hit(string rule, string severity, int confidence, string category = "secrets", string file = "src/config.py", int line = 14) =>
        new(rule, category, severity, confidence, file, line, rule, $"{rule} found", "masked", null);
}
