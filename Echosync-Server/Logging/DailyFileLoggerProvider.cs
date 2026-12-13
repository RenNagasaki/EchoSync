using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Echosync.Server.Logging;

[ProviderAlias("File")]
public sealed class DailyFileLoggerProvider(string directory, TimeProvider timeProvider) : ILoggerProvider
{
    private readonly Lock gate = new();
    private StreamWriter? writer;
    private DateOnly writerDate;
    private bool failing;
    private bool disposed;

    public static string FileNameFor(DateOnly date) =>
        $"echosync-{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log";

    public ILogger CreateLogger(string categoryName) => new DailyFileLogger(categoryName, this);

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            writer?.Dispose();
            writer = null;
        }
    }

    internal void Write(string category, LogLevel level, string message, Exception? exception)
    {
        lock (gate)
        {
            if (disposed)
                return;

            var now = timeProvider.GetLocalNow();
            try
            {
                var target = WriterFor(DateOnly.FromDateTime(now.DateTime));
                target.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {category}: {message}"));
                if (exception is not null)
                    target.WriteLine(exception.ToString());
                failing = false;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                writer?.Dispose();
                writer = null;
                if (!failing)
                    Console.Error.WriteLine($"File log in '{directory}' unavailable: {e.Message}");
                failing = true;
            }
        }
    }

    private StreamWriter WriterFor(DateOnly date)
    {
        if (writer is not null && writerDate == date)
            return writer;

        writer?.Dispose();
        writer = null;
        Directory.CreateDirectory(directory);
        var stream = new FileStream(Path.Combine(directory, FileNameFor(date)), FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        writer = new StreamWriter(stream) { AutoFlush = true };
        writerDate = date;
        return writer;
    }

    private sealed class DailyFileLogger(string category, DailyFileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            provider.Write(category, logLevel, formatter(state, exception), exception);
        }
    }
}
