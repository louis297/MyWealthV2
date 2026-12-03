using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

/// <summary>
/// The lines a run of the rich seed logs: a provider that hands out <see cref="Services"/>, the host's services with a
/// logger factory that writes to <see cref="Lines"/> as well.
/// </summary>
internal sealed class CapturedLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public CapturedLogs(IServiceProvider inner)
    {
        Services = new LoggedServices(inner, LoggerFactory.Create(builder => builder.AddProvider(this)));
    }

    public IServiceProvider Services { get; }

    public IReadOnlyList<string> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => new Logger(_lines);

    public void Dispose()
    {
    }

    private sealed class LoggedServices(IServiceProvider inner, ILoggerFactory loggers) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(ILoggerFactory) ? loggers : inner.GetService(serviceType);
    }

    private sealed class Logger(ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue(formatter(state, exception));
    }
}
