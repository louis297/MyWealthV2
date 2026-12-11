using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MyWealthV2.Application.FunctionalTests.Infrastructure;

/// <summary>
/// Every line the functional web host logs, formatted as the host's own loggers format it, with the exception's
/// message. One per host; <see cref="TestApp.ResetState"/> clears it before each test. Used to prove what a log line
/// may not hold (due-diligence-records R28).
/// </summary>
public sealed class CapturedWebApiLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyList<string> Lines => [.. _lines];

    public void Clear() => _lines.Clear();

    public ILogger CreateLogger(string categoryName) => new Logger(_lines, categoryName);

    public void Dispose()
    {
    }

    private sealed class Logger(ConcurrentQueue<string> lines, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            lines.Enqueue($"{logLevel} {category}: {formatter(state, exception)} {exception}");
    }
}
