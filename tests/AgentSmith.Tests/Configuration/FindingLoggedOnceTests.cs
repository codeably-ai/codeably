using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Configuration;

/// <summary>
/// 2026-12-17-3524c: a configuration finding is logged when it appears, not on every configuration read. The findings store
/// answers whether a recorded finding is new — by value, across the nested republishes of one load — and the normalizer
/// logs only a new one. What the dashboard reads (All) and when Changed fires are untouched.
/// </summary>
public sealed class FindingLoggedOnceTests
{
    private readonly StartupFindings _findings = new();
    private readonly RecordingLoggerProvider _logs = new();

    [Fact]
    public void ProjectConfigNormalizer_SameFindingTwoLoads_LogsOnce()
    {
        var normalizer = Normalizer();

        Load(normalizer, EmptyTriggerStatuses());
        Load(normalizer, EmptyTriggerStatuses());

        Logged().Should().Be(1);
        _findings.All.Should().ContainSingle(f => f.Field == "trigger_statuses");
    }

    [Fact]
    public void ProjectConfigNormalizer_FindingGoneAndBack_LogsAgain()
    {
        var normalizer = Normalizer();

        Load(normalizer, EmptyTriggerStatuses());
        Load(normalizer, new RawProjectEntry { JiraTrigger = new JiraTriggerConfig { TriggerStatuses = ["Open"] } });
        Load(normalizer, EmptyTriggerStatuses());

        Logged().Should().Be(2);
    }

    [Fact]
    public void StartupFindings_Record_OverlappingRepublishes_NewOnlyOnce()
    {
        using var outer = _findings.Republish(StartupSubsystems.Configuration);
        bool first, second;
        using (_findings.Republish(StartupSubsystems.Configuration)) first = _findings.Record(Finding("empty"));
        using (_findings.Republish(StartupSubsystems.Configuration)) second = _findings.Record(Finding("empty"));

        (first, second).Should().Be((true, false));
    }

    [Fact]
    public void StartupFindings_Record_RewordedSameIdentity_IsNew()
    {
        _findings.Record(Finding("empty"));

        _findings.Record(Finding("empty, reworded")).Should().BeTrue("a finding is new by its value, not its identity");
    }

    [Fact]
    public void StartupFindings_Record_SameFindingInsideRepublish_IsNotNew()
    {
        _findings.Record(Finding("empty")).Should().BeTrue();

        using (_findings.Republish(StartupSubsystems.Configuration))
            _findings.Record(Finding("empty")).Should().BeFalse("the picture before the republish held it");
        _findings.Record(Finding("empty")).Should().BeFalse("it is held");
    }

    [Fact]
    public void StartupFindings_Record_NewOrNot_LeavesChangedAsItWas()
    {
        var changes = 0;
        _findings.Changed += () => changes++;
        _findings.Record(Finding("empty"));
        using (_findings.Republish(StartupSubsystems.Configuration)) _findings.Record(Finding("empty"));

        changes.Should().Be(1, "the republish recorded the same picture again");
    }

    private void Load(ProjectConfigNormalizer normalizer, RawProjectEntry project)
    {
        using var load = _findings.Republish(StartupSubsystems.Configuration);
        using var materialize = _findings.Republish(StartupSubsystems.Configuration);
        normalizer.Normalize("proj", project);
    }

    private ProjectConfigNormalizer Normalizer() =>
        new(LoggerFactory.Create(b => b.AddProvider(_logs)).CreateLogger<ProjectConfigNormalizer>(), _findings);

    private int Logged() => _logs.Entries.Count(e => e.Message.Contains("trigger_statuses is empty", StringComparison.Ordinal));

    private static RawProjectEntry EmptyTriggerStatuses() => new() { JiraTrigger = new JiraTriggerConfig { TriggerStatuses = [] } };

    private static StartupFinding Finding(string reason) =>
        new(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory, reason, "proj", "jira", "trigger_statuses");
}
