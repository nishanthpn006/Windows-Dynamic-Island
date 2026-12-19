using Island.Core.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Island.App;

/// <summary>Sends log entries to the rolling file. Never log window titles or user content.</summary>
internal sealed class FileLoggerProvider(RollingFileLog log) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new FileLogger(log, categoryName.Split('.')[^1]);

    public void Dispose() { }

    private sealed class FileLogger(RollingFileLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {logLevel} {category}: {formatter(state, exception)}";
            log.Write(exception is null ? line : $"{line}{Environment.NewLine}{exception}");
        }
    }
}
