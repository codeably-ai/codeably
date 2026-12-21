using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.Deployment;
using AgentSmith.Tests.RunConnections;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.DeployWatch;

/// <summary>2026-12-20-7534i: a deploy that settled green gets one watch once settle + lag + window passed, if the project's
/// window is above 0 and a connection of its environment answers the preset's agent; otherwise none, said on the record.</summary>
public sealed class DeployWatchStartTests : IDisposable
{
    private readonly DeployWatchStore _store = new();
    private readonly FakeLauncher _launcher = new();
    private readonly SettableClock _clock = new() { Now = DeployWatchStore.Settled.AddMinutes(45) };

    public void Dispose() => _store.Dispose();

    private static AgentSmithConfig Config(int window, int lag = 10) => new()
    {
        Projects = new() { ["p"] = new ResolvedProject { Name = "p", DeployWatch = new DeployWatchConfig { WindowMinutes = window, RolloutLagMinutes = lag } } },
    };

    private DeployWatchStart Start(string environment = "prod") => new(_store.Repository(),
        new ConnectionSelection(new ConnectionDoubles(ConnectionDoubles.Grafana() with { Environment = environment }).Data.Store.Object),
        _launcher, _clock, NullLogger<DeployWatchStart>.Instance);

    [Fact]
    public async Task DeployFollowPass_GreenSettledPastWindow_StartsWatchOnce()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1"), DeployWatchStore.Green("d-0", version: "v1", delivered: DeployWatchStore.Settled.AddDays(-1).UtcTicks));
        await _store.Repository().DecideAsync("d-0", string.Empty, null, default);

        _clock.Now = DeployWatchStore.Settled.AddMinutes(39);
        await Start().StartDueAsync(Config(30), default);
        _launcher.Launches.Should().BeEmpty("T0 is settle + 10, so the after window ends at settle + 40");

        _clock.Now = DeployWatchStore.Settled.AddMinutes(41);
        await Task.WhenAll(Start().StartDueAsync(Config(30), default), Start().StartDueAsync(Config(30), default));
        await Start().StartDueAsync(Config(30), default);

        var launch = _launcher.Launches.Should().ContainSingle().Subject;
        (launch.PreviousVersion, launch.At, launch.WindowMinutes).Should().Be(("v1", DeployWatchStore.Settled.AddMinutes(10), 30));
        var record = await _store.RecordAsync("d-1");
        record.WatchRunId.Should().Be(launch.RunId);
        record.Note.Should().Contain($"deploy watch started as run {launch.RunId}");
    }

    [Fact]
    public async Task DeployFollowPass_WindowZero_StartsNoWatch()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1"));

        await Start().StartDueAsync(Config(0), default);

        _launcher.Launches.Should().BeEmpty();
        (await _store.RecordAsync("d-1")).WatchRunId.Should().BeEmpty("the watch is off, decided once");
    }

    [Fact]
    public async Task DeployFollowPass_NoConnectionInEnvironment_NotesNoWatch()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1", environment: "Test "));

        await Start(environment: "prod").StartDueAsync(Config(30), default);

        _launcher.Launches.Should().BeEmpty();
        var record = await _store.RecordAsync("d-1");
        record.WatchRunId.Should().BeEmpty();
        record.Note.Should().Contain("no deploy watch: no connection of environment 'Test' answers agent 'coder'");
    }

    [Fact]
    public async Task DeployFollowPass_EnvironmentMatch_IsTrimmedAndCaseInsensitive()
    {
        await _store.AddAsync(DeployWatchStore.Green("d-1", environment: " PROD"));

        await Start(environment: "prod ").StartDueAsync(Config(30), default);

        _launcher.Launches.Should().ContainSingle();
    }

    private sealed class FakeLauncher : IDeployWatchLauncher
    {
        public List<DeployWatchLaunch> Launches { get; } = [];

        public (string? AgentId, string? AgentProvider) AgentOf(ResolvedProject project) => ("coder", null);

        public Task LaunchAsync(ResolvedProject project, DeployWatchLaunch launch, CancellationToken ct)
        {
            lock (Launches) Launches.Add(launch);
            return Task.CompletedTask;
        }
    }
}
