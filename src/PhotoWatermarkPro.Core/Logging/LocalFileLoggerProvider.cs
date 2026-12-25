using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace PhotoWatermarkPro.Core.Logging;

/// <summary>
/// Lightweight structured local file logger. Never records image bytes or sensitive image contents.
/// Rotates daily and prunes logs older than 14 days.
/// </summary>
public sealed class LocalFileLoggerProvider : ILoggerProvider
{
    private readonly string _logsDirectory;
    private readonly object _writeLock = new();
    private readonly ConcurrentDictionary<string, LocalFileLogger> _loggers = new();

    public LocalFileLoggerProvider(string logsDirectory)
    {
        _logsDirectory = logsDirectory;
        Directory.CreateDirectory(_logsDirectory);
        PruneOldLogs();
    }

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new LocalFileLogger(name, this));

    internal void WriteEntry(string category, LogLevel level, EventId eventId, string message, Exception? exception)
    {
        var logFile = Path.Combine(_logsDirectory, $"pwp-{DateTime.UtcNow:yyyy-MM-dd}.log");
        var line = $"{DateTime.UtcNow:O} [{level}] [{category}] ({eventId.Id}) {message}";
        if (exception is not null)
        {
            line += $"{Environment.NewLine}  Exception: {exception.GetType().Name}: {exception.Message}";
        }
        line += Environment.NewLine;

        lock (_writeLock)
        {
            try
            {
                File.AppendAllText(logFile, line);
            }
            catch
            {
                // Avoid crashing image workflows if log folder becomes read-only.
            }
        }
    }

    private void PruneOldLogs()
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-14);
            foreach (var file in Directory.GetFiles(_logsDirectory, "pwp-*.log"))
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                    File.Delete(file);
            }
        }
        catch
        {
            // Ignore pruning errors.
        }
    }

    public void Dispose() => _loggers.Clear();

    private sealed class LocalFileLogger(string category, LocalFileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            provider.WriteEntry(category, logLevel, eventId, formatter(state, exception), exception);
        }
    }
}
