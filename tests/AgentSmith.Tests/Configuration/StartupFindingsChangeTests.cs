using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration;

/// <summary>
/// 2026-12-02-b4ac: the findings say when they changed, so the dashboard can be told to read them again.
/// Startup records the same finding over and over; only a change the operator could see counts.
/// </summary>
public sealed class StartupFindingsChangeTests
{
    private readonly StartupFindings _sut = new();
    private int _changes;

    public StartupFindingsChangeTests() => _sut.Changed += () => _changes++;

    [Fact]
    public void Changed_ANewFinding_RaisesOnce()
    {
        _sut.Record(Auth("cannot reach it"));

        _changes.Should().Be(1);
    }

    [Fact]
    public void Changed_TheSameFindingAgain_RaisesNothing()
    {
        _sut.Record(Auth("cannot reach it"));
        _sut.Record(Auth("cannot reach it"));

        _changes.Should().Be(1, "a finding recorded again unchanged shows the operator nothing new");
    }

    [Fact]
    public void Changed_AReworded_RaisesAgain()
    {
        _sut.Record(Auth("cannot reach it"));
        _sut.Record(Auth("it answered 503"));

        _changes.Should().Be(2);
    }

    [Fact]
    public void Changed_AClearThatRemovedAFinding_RaisesOnce()
    {
        _sut.Record(Auth("cannot reach it"));

        _sut.Clear(StartupSubsystems.Auth);
        _sut.Clear(StartupSubsystems.Auth);

        _changes.Should().Be(2, "the second clear removed nothing");
    }

    [Fact]
    public void Republish_TheSameFindingsAgain_RaisesNothing()
    {
        using (_sut.Republish(StartupSubsystems.Configuration)) _sut.Record(Config("a"));
        _changes = 0;

        using (_sut.Republish(StartupSubsystems.Configuration)) _sut.Record(Config("a"));

        _changes.Should().Be(0, "2026-12-06-610a: a clear and the same record again is no change the operator sees");
        _sut.All.Should().ContainSingle();
    }

    [Fact]
    public void Republish_DifferentFindings_RaisesOnceAtTheClose()
    {
        using (_sut.Republish(StartupSubsystems.Configuration)) _sut.Record(Config("a"));
        _changes = 0;

        using (_sut.Republish(StartupSubsystems.Configuration))
        {
            _sut.Record(Config("b"));
            _sut.Record(Config("c", "other"));
            _changes.Should().Be(0, "nothing is said while the picture is being republished");
        }

        _changes.Should().Be(1);
    }

    [Fact]
    public void Republish_NestedScopes_MeasureFromTheFirstOpenToTheLastClose()
    {
        using (_sut.Republish(StartupSubsystems.Configuration)) _sut.Record(Config("a"));
        _changes = 0;

        var outer = _sut.Republish(StartupSubsystems.Configuration);
        using (_sut.Republish(StartupSubsystems.Configuration)) { }
        _sut.Record(Config("a"));
        outer.Dispose();
        outer.Dispose();

        _changes.Should().Be(0, "the inner scope closed without the finding, but the outer one ended where it began");
    }

    [Fact]
    public void Republish_LeavesOtherSubsystemsAlone()
    {
        using var republish = _sut.Republish(StartupSubsystems.Configuration);

        _sut.Record(Auth("cannot reach it"));

        _changes.Should().Be(1, "only the republished subsystem waits for its close");
    }

    [Fact]
    public void Republish_EmptiedSubsystem_RaisesOnce()
    {
        using (_sut.Republish(StartupSubsystems.Configuration)) _sut.Record(Config("a"));
        _changes = 0;

        using (_sut.Republish(StartupSubsystems.Configuration)) { }

        _changes.Should().Be(1);
        _sut.All.Should().BeEmpty();
    }

    private static StartupFinding Config(string reason, string field = "agents") =>
        new(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory, reason, Field: field);

    private static StartupFinding Auth(string reason) =>
        new(StartupSubsystems.Auth, StartupFindingSeverity.Blocking, reason, Field: "authority");
}
