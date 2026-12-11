using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Scans;

/// <summary>2026-12-11-b7d4: an answer that is not an observation array is logged as it was given, so why a scan ended
/// untriaged can be read.</summary>
public sealed class MasterAnswerRejectionLogTests
{
    [Fact]
    public void Read_RejectedAnswer_IsLoggedWhole()
    {
        var logger = new CapturingLogger();
        const string answer = "I will now read the controllers and the auth setup before I report anything.";

        var reading = TolerantJsonParserFactory.CreateMasterAnswerReader().Read(answer, "api-security-master", logger);

        reading.Rejection.Should().NotBeNull();
        logger.Lines.Should().ContainSingle(l => l.Level == LogLevel.Warning
            && l.Text.Contains("api-security-master") && l.Text.Contains(answer));
    }

    [Fact]
    public void Read_ObservationArray_LogsNoRejection()
    {
        var logger = new CapturingLogger();

        TolerantJsonParserFactory.CreateMasterAnswerReader().Read("[]", "security-master", logger);

        logger.Lines.Should().NotContain(l => l.Text.Contains("is not an observation array"));
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Text)> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add((logLevel, formatter(state, exception)));
    }
}
