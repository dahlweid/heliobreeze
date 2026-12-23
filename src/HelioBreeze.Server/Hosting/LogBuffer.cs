namespace HelioBreeze.Server.Hosting;

/// <summary>One captured log entry.</summary>
/// <param name="Sequence">Increasing number, unique per process.</param>
/// <param name="Timestamp">Time the entry was written.</param>
/// <param name="Level">Severity.</param>
/// <param name="Category">Logger category, usually the full type name of the writer.</param>
/// <param name="Message">Formatted message.</param>
/// <param name="Exception">Exception type and message, if one was logged; stack traces are omitted.</param>
public sealed record LogEntry(long Sequence, DateTimeOffset Timestamp, LogLevel Level, string Category, string Message, string? Exception)
{
    /// <summary>Short area of the category: its last segment, e.g. "VentilationController".</summary>
    public string Area => Category[(Category.LastIndexOf('.') + 1)..];
}

/// <summary>Thread-safe ring buffer of the most recent log entries, shown on the web UI's log page.</summary>
public sealed class LogBuffer
{
    /// <summary>Entries in insertion order; the oldest is dropped when <see cref="Capacity"/> is exceeded.</summary>
    private readonly Queue<LogEntry> _entries = new();

    /// <summary>Guards <see cref="_entries"/> and <see cref="_sequence"/>.</summary>
    private readonly Lock _gate = new();

    /// <summary>Last assigned sequence number.</summary>
    private long _sequence;

    /// <summary>Creates a buffer keeping at most <paramref name="capacity"/> entries.</summary>
    /// <param name="capacity">Maximum number of retained entries; must be positive.</param>
    public LogBuffer(int capacity = 1000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Capacity = capacity;
    }

    /// <summary>Raised after an entry was added; handlers run on the logging thread and must be fast.</summary>
    public event Action<LogEntry>? EntryAdded;

    /// <summary>Maximum number of retained entries.</summary>
    public int Capacity { get; }

    /// <summary>Appends an entry, dropping the oldest one when full.</summary>
    /// <param name="timestamp">Time the entry was written.</param>
    /// <param name="level">Severity.</param>
    /// <param name="category">Logger category.</param>
    /// <param name="message">Formatted message.</param>
    /// <param name="exception">Logged exception, if any.</param>
    /// <returns>The stored entry.</returns>
    public LogEntry Add(DateTimeOffset timestamp, LogLevel level, string category, string message, Exception? exception)
    {
        LogEntry entry;
        lock (_gate)
        {
            entry = new LogEntry(++_sequence, timestamp, level, category, message,
                exception is null ? null : $"{exception.GetType().Name}: {exception.Message}");
            _entries.Enqueue(entry);
            if (_entries.Count > Capacity)
                _entries.Dequeue();
        }

        EntryAdded?.Invoke(entry);
        return entry;
    }

    /// <summary>Returns a copy of the retained entries, oldest first.</summary>
    /// <returns>The retained entries.</returns>
    public IReadOnlyList<LogEntry> GetEntries()
    {
        lock (_gate)
            return [.. _entries];
    }
}

/// <summary>Logger provider writing into a <see cref="LogBuffer"/>.</summary>
/// <param name="buffer">The buffer receiving the entries.</param>
/// <param name="time">Clock for the timestamps.</param>
[ProviderAlias("LogBuffer")]
public sealed class LogBufferProvider(LogBuffer buffer, TimeProvider time) : ILoggerProvider
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new BufferLogger(buffer, time, categoryName);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <summary>Logger for one category; filtering by level is done by the logging framework.</summary>
    private sealed class BufferLogger(LogBuffer buffer, TimeProvider time, string category) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                buffer.Add(time.GetUtcNow(), logLevel, category, formatter(state, exception), exception);
        }
    }
}
